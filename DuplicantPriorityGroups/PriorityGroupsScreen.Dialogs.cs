using System;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DuplicantPriorityGroups
{
    internal sealed partial class PriorityGroupsScreen
    {
        private GameObject dialogWindow;

        internal void ShowAssignment(IAssignableIdentity identity)
        {
            var dialog = Dialog("Assign priority group", 400, 460);
            var list = new PPanel("Groups")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = new Vector2(1, 0)
            };
            MinionAssignablesProxy proxy = identity.GetSoleOwner().GetComponent<MinionAssignablesProxy>();
            PriorityGroupsData data = PriorityGroupsData.Instance;
            string selected = data.State.GroupFor(PriorityGroupsData.MemberId(identity));
            foreach (PriorityGroup group in data.State.DisplayOrder())
                list.AddChild(Button("Assign_" + group.Id,
                    group.Name + (group.Id == selected ? " (current)" : ""),
                    "Apply this group's priorities to " + identity.GetProperName() + ".",
                    _ => AssignMember(proxy, group.Id)));
            dialog.Body.AddChild(new PScrollPane("Scroll")
            {
                Child = list,
                ScrollVertical = true,
                FlexSize = Vector2.one,
                TrackSize = 12
            }.AddOnRealize(go => go.GetComponent<ScrollRect>().viewport.gameObject.AddOrGet<RectMask2D>()));
            Show(dialog);
        }

        private void ShowNameDialog(PriorityGroup group)
        {
            var dialog = Dialog(group == null ? "New priority group" : "Rename priority group", 420, 200);
            string name = group?.Name ?? "";
            GameObject errorLabel = null;
            dialog.Body.AddChild(new PTextField("GroupName")
            {
                Text = name,
                PlaceholderText = "Group name",
                MaxLength = PriorityGroupState.MaxNameLength,
                MinWidth = 320,
                OnTextChanged = (_, value) => name = value
            }.SetKleiBlueStyle());
            dialog.Body.AddChild(new PLabel("NameError") { Text = " ", DynamicSize = true }
                .AddOnRealize(go => errorLabel = go));
            dialog.Body.AddChild(Button("SaveName", "Save", "Save this group name.", _ =>
            {
                PriorityGroupsData data = PriorityGroupsData.Instance;
                try
                {
                    data.State.ValidateName(name, group?.Id);
                }
                catch (ArgumentException error)
                {
                    SetText(errorLabel, error.Message);
                    return;
                }
                CloseDialog();
                if (group == null)
                {
                    data.State.Create(name, data.Preset(data.State.Get(PriorityGroupState.DefaultId)));
                    Arrange(comparison, reversed);
                }
                else
                {
                    data.State.Rename(group.Id, name);
                    RefreshGroup(group.Id);
                }
            }));
            Show(dialog);
        }

        private void ShowDelete(PriorityGroup group)
        {
            var dialog = Dialog("Delete " + group.Name + "?", 460, 180);
            dialog.Body.AddChild(new PLabel("DeleteHelp")
            {
                Text = "Members move to Default and keep their current priorities."
            });
            dialog.Body.AddChild(Button("ConfirmDelete", "Delete", "Delete this group.", _ =>
            {
                PriorityGroupsData.Instance.State.Delete(group.Id);
                CloseDialog();
                // Former members now belong to Default.
                RefreshGroup(PriorityGroupState.DefaultId);
            }));
            Show(dialog);
        }

        private static PDialog Dialog(string title, float width, float height)
        {
            var dialog = new PDialog("PriorityGroupsDialog")
            {
                Title = title,
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(width, height),
                MaxSize = new Vector2(width, height),
                Draggable = true
            };
            dialog.Body.Direction = PanelDirection.Vertical;
            dialog.Body.Alignment = TextAnchor.UpperLeft;
            dialog.Body.Spacing = 8;
            dialog.AddButton("close", "Close", null, null, null);
            return dialog;
        }

        private void Show(PDialog dialog)
        {
            CloseDialog();
            dialog.AddOnRealize(go => dialogWindow = go);
            dialog.DialogClosed = _ => dialogWindow = null;
            dialog.Show();
        }

        private void CloseDialog()
        {
            if (dialogWindow != null)
                dialogWindow.GetComponent<KScreen>().Deactivate();
            dialogWindow = null;
        }
    }
}
