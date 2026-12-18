using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed partial class PriorityGroupsScreen
    {
        internal const float AwayIconSize = 16;
        internal const int TransitWorld = 255;
        private static readonly Color PickColor = new Color(0.33f, 0.53f, 0.78f, 0.35f);
        private readonly Dictionary<TableRow, GroupMemberInfo> members = new Dictionary<TableRow, GroupMemberInfo>();
        private readonly List<TableRow> removedMembers = new List<TableRow>();
        private TableRow picked;

        internal TableRow Picked => picked;

        // Runs after the game's own name loader, and every second for the location refresh.
        private bool LoadMember(TableRow row, IAssignableIdentity identity, GameObject nameWidget)
        {
            if (identity == null || row == null)
                return false;
            GroupMemberInfo info = nameWidget.GetComponent<GroupMemberInfo>();
            if (info == null)
            {
                info = nameWidget.AddComponent<GroupMemberInfo>();
                info.Row = row;
                EnableMemberDrag(row);
                HookPick(row, nameWidget);
                BuildMemberOverlays(row, info);
            }
            members[row] = info;
            if (info.Identity != identity)
            {
                info.Identity = identity;
                info.Proxy = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>();
                info.MemberId = PriorityGroupsData.MemberId(identity);
            }
            GameObject target = info.Proxy.GetTargetGameObject();
            WorldContainer world = target == null ? null : target.GetMyWorld();
            bool moved = world != info.World || info.Location == null;
            if (moved)
            {
                info.World = world;
                info.WorldId = world == null ? TransitWorld : world.id;
                info.Entity = world == null ? null : world.GetComponent<ClusterGridEntity>();
            }
            // Rockets can be renamed without anyone moving.
            info.Location = info.Entity == null
                ? (world == null ? "In transit" : world.GetProperName()) : info.Entity.Name;
            return moved;
        }

        // Unity's GetComponentInParent skips inactive objects, and collapsed sections hide their rows.
        private static TableRow RowOf(GameObject widget)
        {
            for (Transform node = widget.transform; node != null; node = node.parent)
            {
                TableRow row = node.GetComponent<TableRow>();
                if (row != null)
                    return row;
            }
            return null;
        }

        private void BuildMemberOverlays(TableRow row, GroupMemberInfo info)
        {
            if (columns[PortraitColumn].widgets_by_row.TryGetValue(row, out GameObject portrait))
            {
                // A small badge in the portrait corner, so it takes no width from the name column.
                var icon = new GameObject("AwayIcon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(portrait.transform, false);
                icon.AddComponent<LayoutElement>().ignoreLayout = true;
                var rect = (RectTransform)icon.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
                rect.sizeDelta = new Vector2(AwayIconSize, AwayIconSize);
                rect.anchoredPosition = Vector2.zero;
                info.AwayIcon = icon.GetComponent<Image>();
                info.AwayIcon.preserveAspect = true;
                info.AwayIcon.raycastTarget = true;
                info.AwayTip = icon.AddComponent<ToolTip>();
                icon.SetActive(false);
            }
            var highlight = new GameObject("PickHighlight", typeof(RectTransform), typeof(Image));
            highlight.transform.SetParent(row.transform, false);
            highlight.transform.SetAsFirstSibling();
            highlight.AddComponent<LayoutElement>().ignoreLayout = true;
            var area = (RectTransform)highlight.transform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            Image image = highlight.GetComponent<Image>();
            image.color = PickColor;
            image.raycastTarget = false;
            highlight.SetActive(false);
            info.PickHighlight = highlight;
        }

        // Shows where a duplicant is when they are away from the planet they are listed under.
        private static void ShowAway(GroupMemberInfo info, int sectionWorld, bool clustered)
        {
            if (info.AwayIcon == null)
                return;
            bool away = clustered && info.WorldId != sectionWorld;
            Sprite sprite = away && info.Entity != null ? info.Entity.GetUISprite() : null;
            if (info.AwayIcon.gameObject.activeSelf != away)
                info.AwayIcon.gameObject.SetActive(away);
            if (!away || (info.ShownAwaySprite == sprite && info.ShownAwayLocation == info.Location))
                return;
            info.AwayIcon.sprite = sprite;
            info.AwayIcon.color = sprite == null ? new Color(1, 1, 1, 0.6f) : Color.white;
            info.AwayTip.SetSimpleTooltip("Away from this planet.\nCurrently on: " + info.Location);
            info.ShownAwaySprite = sprite;
            info.ShownAwayLocation = info.Location;
        }

        // The game's own click still selects the duplicant; this only adds picking.
        private void HookPick(TableRow row, GameObject nameWidget)
        {
            KButton name = nameWidget.GetComponentInChildren<KButton>(true);
            if (row.selectMinionButton != null)
                row.selectMinionButton.onClick += () => TogglePick(row);
            if (name != null && name != row.selectMinionButton)
                name.onClick += () => TogglePick(row);
        }

        // Clicking a duplicant picks them; each other group then offers a Move here button.
        internal void TogglePick(TableRow row)
        {
            Pick(picked == row ? null : row);
        }

        internal void Pick(TableRow row)
        {
            if (picked != null && members.TryGetValue(picked, out GroupMemberInfo old) && old.PickHighlight != null)
                old.PickHighlight.SetActive(false);
            picked = row;
            if (picked != null && members.TryGetValue(picked, out GroupMemberInfo info) && info.PickHighlight != null)
                info.PickHighlight.SetActive(true);
            ShowMoveButtons();
        }

        private void ShowMoveButtons()
        {
            GroupMemberInfo info = null;
            bool active = picked != null && members.TryGetValue(picked, out info);
            // Default appears once per planet, so compare groups rather than headers.
            string current = active ? GroupIdOf(picked) : null;
            foreach (GroupHeader header in headers.Values)
            {
                bool show = active && header.Group.Id != current;
                if (header.MoveButton.activeSelf != show)
                    header.MoveButton.SetActive(show);
                if (header.DeleteButton != null && header.DeleteButton.activeSelf == show)
                    header.DeleteButton.SetActive(!show);
                if (show)
                    header.MoveButton.AddOrGet<ToolTip>().SetSimpleTooltip("Move " +
                        info.Identity.GetProperName() + " to " + header.Group.Name + ".");
            }
        }

        private void MoveHere(GroupHeader header)
        {
            if (picked == null || !members.TryGetValue(picked, out GroupMemberInfo info))
            {
                Pick(null);
                return;
            }
            Pick(null);
            AssignMember(info.Proxy, header.Group.Id);
        }

        internal int MemberId(TableRow row)
        {
            return members.TryGetValue(row, out GroupMemberInfo info) && info.Identity == row.GetIdentity()
                ? info.MemberId : PriorityGroupsData.MemberId(row.GetIdentity());
        }

        internal string GroupIdOf(TableRow row)
        {
            return PriorityGroupsData.Instance.State.GroupFor(MemberId(row));
        }

        internal PriorityGroupDropTarget HeaderTargetFor(TableRow row)
        {
            return rowHeaders.TryGetValue(row, out GroupHeader header)
                ? header.Root.GetComponent<PriorityGroupDropTarget>() : null;
        }

        // Drops members whose rows the game removed, so they are not refreshed or picked.
        private void ForgetRemovedMembers()
        {
            removedMembers.Clear();
            foreach (TableRow row in members.Keys)
                if (row == null || !screen.all_sortable_rows.Contains(row))
                    removedMembers.Add(row);
            foreach (TableRow row in removedMembers)
            {
                members.Remove(row);
                if (picked == row)
                    picked = null;
            }
        }

        internal static bool Clustered => DlcManager.FeatureClusterSpaceEnabled();

        private static int FirstWorld()
        {
            List<int> worlds = ClusterManager.Instance.GetWorldIDsSorted();
            return worlds.Count == 0 ? 0 : worlds[0];
        }

        private static int NewGroupWorld()
        {
            if (!Clustered)
                return FirstWorld();
            int active = ClusterManager.Instance.activeWorldId;
            return ClusterManager.Instance.GetWorld(active) == null ? FirstWorld() : active;
        }

        // Unity moves rows only after a layout pass, so callers rebuild before measuring.
        internal static float ScrollPositionFor(RectTransform content, RectTransform viewport, RectTransform target)
        {
            float hidden = content.rect.height - viewport.rect.height;
            if (hidden <= 0)
                return 1;
            Rect bounds = target.rect;
            Vector3 top = content.InverseTransformPoint(target.TransformPoint(new Vector3(0, bounds.yMax, 0)));
            float fromTop = content.rect.yMax - top.y;
            return Mathf.Clamp01(1 - fromTop / hidden);
        }

        private void ScrollTo(GameObject target)
        {
            ScrollRect scroll = screen.scroll_content_transform.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null)
                return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            scroll.verticalNormalizedPosition =
                ScrollPositionFor(scroll.content, viewport, (RectTransform)target.transform);
        }

        private static GameObject NobodyRow(GameObject divider)
        {
            HierarchyReferences references = divider.GetComponent<HierarchyReferences>();
            return references != null && references.HasReference("NobodyRow")
                ? references.GetReference("NobodyRow").gameObject : null;
        }
    }

    internal sealed class GroupMemberInfo : MonoBehaviour
    {
        internal TableRow Row;
        internal IAssignableIdentity Identity;
        internal MinionAssignablesProxy Proxy;
        internal int MemberId;
        internal WorldContainer World;
        internal int WorldId;
        internal ClusterGridEntity Entity;
        internal string Location;
        internal Image AwayIcon;
        internal ToolTip AwayTip;
        internal Sprite ShownAwaySprite;
        internal string ShownAwayLocation;
        internal GameObject PickHighlight;
    }
}
