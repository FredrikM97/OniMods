using System;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed partial class PriorityGroupsScreen
    {
        internal const string DeleteConfirmationTitle = "Delete priority group?";

        private void CreateGroup()
        {
            PriorityGroupsData data = PriorityGroupsData.Instance;
            int world = NewGroupWorld();
            string name = "New Group";
            int suffix = 2;
            while (data.State.Groups.Exists(group =>
                (group.Id == PriorityGroupState.DefaultId || group.WorldId == world) &&
                string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase)))
                name = "New Group " + suffix++;
            PriorityGroup created = data.State.Create(name,
                data.Preset(data.State.Get(PriorityGroupState.DefaultId)), world);
            Arrange(comparison, reversed);
            GroupHeader header = headers[created.Id];
            BeginGroupRename(created, header);
            ScrollTo(header.Root);
        }

        private void DeleteGroup(PriorityGroup group)
        {
            PriorityGroupsData data = PriorityGroupsData.Instance;
            var confirm = new PDialog("ConfirmDeletePriorityGroup")
            {
                Title = DeleteConfirmationTitle,
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(460, 220),
                MaxSize = new Vector2(620, 360)
            };
            confirm.Body.AddChild(new PLabel("DeleteGroupMessage")
            {
                Text = "Delete \"" + group.Name + "\"?\nIts duplicants will move to \"" +
                    data.State.Get(PriorityGroupState.DefaultId).Name +
                    "\" and keep their current priorities.",
                FlexSize = new Vector2(1, 0)
            });
            confirm.AddButton("cancel", "Cancel", null, null, null);
            confirm.AddButton("confirm", "Delete", null, null, null);
            confirm.AddOnRealize(go =>
            {
                foreach (KButton button in go.transform.GetComponentsInChildren<KButton>(true))
                    if (button.gameObject.name == "cancel" || button.gameObject.name == "confirm")
                    {
                        LayoutElement size = button.gameObject.AddOrGet<LayoutElement>();
                        size.minWidth = 120;
                        size.minHeight = 46;
                    }
            });
            confirm.DialogClosed = action =>
            {
                if (action == "confirm")
                {
                    data.State.Delete(group.Id);
                    RefreshGroup(PriorityGroupState.DefaultId);
                }
            };
            confirm.Show();
        }
    }
}
