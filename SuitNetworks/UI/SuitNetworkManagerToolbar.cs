using System;
using PeterHan.PLib.UI;
using UnityEngine;

namespace SuitNetworks
{
    internal sealed class SuitNetworkManagerToolbar
    {
        private readonly System.Action create;
        private readonly System.Action delete;
        private readonly System.Action rename;
        private readonly System.Action toggleDefault;
        private readonly System.Action toggleDetails;

        private GameObject createButton;
        private GameObject deleteButton;
        private GameObject renameButton;
        private GameObject defaultButton;
        private GameObject detailsButton;
        private GameObject rightActions;
        private GameObject toolbar;

        internal SuitNetworkManagerToolbar(System.Action create, System.Action delete,
            System.Action rename, System.Action toggleDefault, System.Action toggleDetails)
        {
            this.create = create;
            this.delete = delete;
            this.rename = rename;
            this.toggleDefault = toggleDefault;
            this.toggleDetails = toggleDetails;
        }

        internal PPanel Build()
        {
            var createButton = CreateButton("CreateNetwork", "New", "Create a group",
                create, go => this.createButton = go);
            var deleteButton = CreateButton("DeleteNetwork", "Delete", "Delete the selected group",
                delete, go => this.deleteButton = go);
            var renameButton = CreateButton("RenameNetwork", "Rename", "Rename the selected group",
                rename, go => this.renameButton = go);
            var detailsButton = CreateButton("GroupDetailsToggle", "Docks",
                "Show docks assigned to this group", toggleDetails, go => this.detailsButton = go);
            var defaultButton = CreateButton("NetworkDefaultToggle", "Default: Allow",
                "Toggle the default access for this group", toggleDefault, go =>
            {
                this.defaultButton = go;
                go.SetActive(false);
            });

            var groupActions = new PPanel("GroupManagementActions")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleCenter,
                Spacing = 8,
                FlexSize = new Vector2(0.34f, 0)
            }.AddChild(createButton).AddChild(deleteButton).AddChild(renameButton)
             .AddOnRealize(go => SuitNetworkUI.SetFlexWidth(go, 0.34f));
            var rightActions = new PPanel("GroupOtherActions")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleRight,
                Spacing = 12,
                FlexSize = new Vector2(0.66f, 0)
            }.AddChild(defaultButton).AddChild(detailsButton)
             .AddOnRealize(go =>
             {
                 this.rightActions = go;
                 SuitNetworkUI.SetFlexWidth(go, 0.66f);
             });

            return new PPanel("GroupActions")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                // The dialog footer is 11px wider on each side than the panels above it.
                Margin = new RectOffset(11, 11, 0, 0),
                FlexSize = new Vector2(1, 0)
            }.AddChild(groupActions).AddChild(rightActions)
             .AddOnRealize(go => toolbar = go);
        }

        internal void AttachToDialog(GameObject dialog)
        {
            Transform doneButton = FindChild(dialog.transform, "done");
            if (doneButton == null || toolbar == null || rightActions == null)
                throw new InvalidOperationException("Suit Groups could not find its dialog footer controls.");

            Transform footer = doneButton.parent;
            SuitNetworkUI.SetFlexWidth(footer.gameObject, 1);
            doneButton.SetParent(rightActions.transform, false);
            toolbar.transform.SetParent(footer, false);
            toolbar.transform.SetAsFirstSibling();
            SuitNetworkUI.SetFlexWidth(toolbar, 1);
        }

        internal void SetSelection(SuitNetwork network, bool editing)
        {
            bool hasSelection = network != null;
            if (createButton != null)
                PButton.SetButtonEnabled(createButton, !editing);
            if (deleteButton != null)
                PButton.SetButtonEnabled(deleteButton, hasSelection && !editing);
            if (renameButton != null)
                PButton.SetButtonEnabled(renameButton, hasSelection && !editing);
            if (detailsButton != null)
                detailsButton.SetActive(hasSelection);
            if (defaultButton != null)
                defaultButton.SetActive(hasSelection);
            if (hasSelection)
                SetDefaultPermission(network.DefaultPermission);
        }

        internal void SetDefaultPermission(SuitPermission permission)
        {
            SuitNetworkUI.SetButtonText(defaultButton, "Default: " + permission);
        }

        internal void SetDetailsTab(bool showingDocks)
        {
            SuitNetworkUI.SetButtonText(detailsButton, showingDocks ? "Duplicants" : "Docks");
            ToolTip tooltip = detailsButton == null
                ? null
                : detailsButton.GetComponent<ToolTip>();
            if (tooltip != null)
                tooltip.SetSimpleTooltip(showingDocks
                ? "Return to duplicant access"
                : "Show docks assigned to this group");
        }

        private static PButton CreateButton(string name, string text, string tooltip,
            System.Action onClick, PUIDelegates.OnRealize onRealize)
        {
            var button = new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(onRealize);
            button.OnClick += source => onClick();
            return button;
        }

        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                    return child;
                Transform nested = FindChild(child, childName);
                if (nested != null)
                    return nested;
            }
            return null;
        }

    }
}
