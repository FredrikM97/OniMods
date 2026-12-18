using System;
using UnityEngine;
using UnityEngine.UI;
using PeterHan.PLib.UI;

namespace DuplicantPriorityGroups
{
    internal sealed class GroupColumn : TableColumn
    {
        private readonly PriorityGroupsScreen owner;
        private SaveGame cachedSave;
        private PriorityGroupsData cachedData;
        internal const float ButtonSize = 28;
        internal const float IconSize = 20;
        internal const float IconGap = 2;
        internal const float CellWidth = ButtonSize + IconGap + IconSize;
        private const string AssignHelp =
            "Choose a group, or drag this button onto a group header. Joining applies its priorities immediately.";

        internal GroupColumn(PriorityGroupsScreen owner) : base(null, null)
        {
            this.owner = owner;
            on_load_action = Load;
        }

        public override GameObject GetHeaderWidget(GameObject parent)
        {
            return Attach(new GameObject("GroupHeading", typeof(RectTransform)), parent);
        }

        public override GameObject GetDefaultWidget(GameObject parent)
        {
            return Attach(new GameObject("NewDuplicantGroup", typeof(RectTransform)), parent);
        }

        public override GameObject GetMinionWidget(GameObject parent)
        {
            GameObject button = PriorityGroupsScreen.IconButton("AssignGroup", PUITuning.Images.Arrow, AssignHelp,
                PriorityGroupsScreen.CellStyle, source =>
                {
                    TableRow row = source.GetComponentInParent<TableRow>();
                    owner.ShowAssignment(row.GetIdentity());
                }).Build();
            button.AddComponent<PriorityGroupDragSource>().Initialize(owner);
            var cell = new GameObject("GroupCell", typeof(RectTransform));
            Place(button, cell, 0, ButtonSize);
            var icon = new GameObject("LocationIcon", typeof(RectTransform), typeof(Image));
            Place(icon, cell, 1, IconSize);
            Image image = icon.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = true;
            image.color = Color.clear;
            GroupLocationBadge badge = cell.AddComponent<GroupLocationBadge>();
            badge.Icon = image;
            badge.Button = button;
            return Attach(cell, parent);
        }

        internal int MemberId(TableRow row)
        {
            if (widgets_by_row.TryGetValue(row, out GameObject widget))
            {
                GroupLocationBadge badge = widget.GetComponent<GroupLocationBadge>();
                IAssignableIdentity identity = row.GetIdentity();
                if (badge.Identity != identity)
                    CacheIdentity(identity, badge);
                return badge.MemberId;
            }
            return PriorityGroupsData.MemberId(row.GetIdentity());
        }

        // Pins a square child to the left or right edge of the cell, centred vertically.
        private static void Place(GameObject child, GameObject cell, float side, float size)
        {
            child.transform.SetParent(cell.transform, false);
            var rect = (RectTransform)child.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(side, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = Vector2.zero;
        }

        private static GameObject Attach(GameObject go, GameObject parent)
        {
            go.transform.SetParent(parent.transform, false);
            LayoutElement size = go.AddOrGet<LayoutElement>();
            size.layoutPriority = 10;
            size.minWidth = size.preferredWidth = CellWidth;
            size.minHeight = size.preferredHeight = ButtonSize;
            size.flexibleWidth = 0;
            size.flexibleHeight = 0;
            go.AddOrGet<RectMask2D>();
            return go;
        }

        private void Load(IAssignableIdentity identity, GameObject widget)
        {
            if (identity == null)
                return;
            PriorityGroupsData data = GetData();
            GroupLocationBadge badge = widget.GetComponent<GroupLocationBadge>();
            // This runs every second per duplicant, so lookups that only change with the row are cached.
            if (badge.Identity != identity)
                CacheIdentity(identity, badge);
            string groupId = data.State.GroupFor(badge.MemberId);
            PriorityGroup group = badge.Group;
            if (group == null || group.Id != groupId)
                group = data.State.Get(groupId);
            GameObject target = badge.Proxy.GetTargetGameObject();
            WorldContainer world = target == null ? null : target.GetMyWorld();
            bool moved = world != badge.World || badge.Location == null;
            if (moved)
            {
                badge.World = world;
                badge.Entity = world == null ? null : world.GetComponent<ClusterGridEntity>();
            }
            ClusterGridEntity entity = badge.Entity;
            string location = entity == null ? (world == null ? "In transit" : world.GetProperName()) : entity.Name;
            if (!moved && badge.Group == group && badge.GroupName == group.Name && badge.Location == location)
                return;
            badge.Group = group;
            badge.GroupName = group.Name;
            badge.Location = location;
            Sprite icon = entity == null ? null : entity.GetUISprite();
            badge.Icon.sprite = icon;
            badge.Icon.color = icon == null ? Color.clear : Color.white;
            badge.Icon.gameObject.AddOrGet<ToolTip>().SetSimpleTooltip(location);
            badge.Button.AddOrGet<ToolTip>().SetSimpleTooltip(
                group.Name + "\n" + location + "\n" + AssignHelp);
        }

        private PriorityGroupsData GetData()
        {
            SaveGame save = SaveGame.Instance;
            if (cachedSave != save)
            {
                cachedSave = save;
                cachedData = null;
            }
            if (cachedData == null && save != null)
                cachedData = save.GetComponent<PriorityGroupsData>();
            return cachedData ?? throw new InvalidOperationException(
                "Priority groups save data is missing.");
        }

        private static void CacheIdentity(IAssignableIdentity identity, GroupLocationBadge badge)
        {
            badge.Identity = identity;
            badge.Proxy = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>();
            badge.MemberId = PriorityGroupsData.MemberId(identity);
        }
    }

    internal sealed class GroupLocationBadge : MonoBehaviour
    {
        internal Image Icon;
        internal GameObject Button;
        internal IAssignableIdentity Identity;
        internal MinionAssignablesProxy Proxy;
        internal int MemberId;
        internal WorldContainer World;
        internal ClusterGridEntity Entity;
        internal PriorityGroup Group;
        internal string GroupName;
        internal string Location;
    }
}
