using UnityEngine;
using UnityEngine.UI;
using PeterHan.PLib.UI;
using TMPro;

namespace DuplicantPriorityGroups
{
    internal sealed class GroupColumn : TableColumn
    {
        private readonly PriorityGroupsScreen owner;

        internal GroupColumn(PriorityGroupsScreen owner) : base(null, null)
        {
            this.owner = owner;
            on_load_action = Load;
        }

        public override GameObject GetHeaderWidget(GameObject parent)
        {
            return Attach(new PLabel("GroupHeading") { Text = "Group / Location" }.Build(), parent);
        }

        public override GameObject GetDefaultWidget(GameObject parent)
        {
            return Attach(new PLabel("NewDuplicantGroup")
            {
                Text = "Default",
                DynamicSize = true,
                TextStyle = PUITuning.Fonts.TextDarkStyle
            }.Build(), parent);
        }

        public override GameObject GetMinionWidget(GameObject parent)
        {
            PButton builder = PriorityGroupsScreen.Button("AssignGroup", "Group",
                "Choose a group, or drag this button onto a group header. Joining applies its priorities immediately.", source =>
                {
                    TableRow row = source.GetComponentInParent<TableRow>();
                    owner.ShowAssignment(row.GetIdentity());
                });
            builder.Sprite = PUITuning.Images.Arrow;
            builder.SpriteSize = new Vector2(20, 20);
            GameObject button = builder.Build();
            button.AddComponent<GroupLocationBadge>();
            button.AddComponent<PriorityGroupDragSource>().Initialize(owner);
            return Attach(button, parent);
        }

        private static GameObject Attach(GameObject go, GameObject parent)
        {
            go.transform.SetParent(parent.transform, false);
            LayoutElement size = go.AddComponent<LayoutElement>();
            size.layoutPriority = 10;
            size.minWidth = size.preferredWidth = 180;
            size.flexibleWidth = 0;
            return go;
        }

        private static void Load(IAssignableIdentity identity, GameObject widget)
        {
            if (identity == null)
            {
                TableRow row = widget.GetComponentInParent<TableRow>();
                if (row.rowType == TableRow.RowType.Default)
                    PriorityGroupsScreen.SetText(widget,
                        PriorityGroupsData.Instance.State.Get(PriorityGroupState.DefaultId).Name);
                return;
            }
            PriorityGroupsData data = PriorityGroupsData.Instance;
            GroupLocationBadge badge = widget.GetComponent<GroupLocationBadge>();
            string groupId = data.State.GroupFor(PriorityGroupsData.MemberId(identity));
            PriorityGroup group = badge.Group;
            if (group == null || group.Id != groupId)
                group = data.State.Get(groupId);
            GameObject target = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>().GetTargetGameObject();
            WorldContainer world = target == null ? null : target.GetMyWorld();
            ClusterGridEntity entity = world == null ? null : world.GetComponent<ClusterGridEntity>();
            string location = entity == null ? (world == null ? "In transit" : world.GetProperName()) : entity.Name;
            if (badge.Group == group && badge.GroupName == group.Name &&
                badge.Location == location && badge.World == world)
                return;
            badge.Group = group;
            badge.GroupName = group.Name;
            badge.Location = location;
            badge.World = world;
            TMP_Text label = widget.GetComponentInChildren<TMP_Text>();
            label.text = group.Name + "\n<size=80%>" + location + "</size>";
            KButton button = widget.GetComponent<KButton>();
            Sprite icon = entity == null ? null : entity.GetUISprite();
            button.fgImage.sprite = icon;
            button.fgImage.color = icon == null ? Color.clear : Color.white;
            widget.AddOrGet<ToolTip>().SetSimpleTooltip(
                location + "\nChoose a group, or drag this button onto a group header. Joining applies its priorities immediately.");
        }
    }

    internal sealed class GroupLocationBadge : MonoBehaviour
    {
        internal WorldContainer World;
        internal PriorityGroup Group;
        internal string GroupName;
        internal string Location;
    }
}
