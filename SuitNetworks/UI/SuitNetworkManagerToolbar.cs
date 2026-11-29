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
        private GameObject defaultAccessRow;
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
            var createButton = new PButton("CreateNetwork")
            {
                Text = "New",
                ToolTip = "Create a group",
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(go => this.createButton = go);
            createButton.OnClick += source => create();

            var deleteButton = new PButton("DeleteNetwork")
            {
                Text = "Delete",
                ToolTip = "Delete the selected group",
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(go => this.deleteButton = go);
            deleteButton.OnClick += source => delete();

            var renameButton = new PButton("RenameNetwork")
            {
                Text = "Rename",
                ToolTip = "Rename the selected group",
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(go => this.renameButton = go);
            renameButton.OnClick += source => rename();

            var detailsButton = new PButton("GroupDetailsToggle")
            {
                Text = "Docks",
                ToolTip = "Show docks assigned to this group",
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(go => this.detailsButton = go);
            detailsButton.OnClick += source => toggleDetails();

            var defaultButton = new PButton("NetworkDefaultToggle")
            {
                Text = "Default: Allow",
                ToolTip = "Toggle the default access for this group",
                Margin = PDialog.BUTTON_MARGIN,
                DynamicSize = true
            }.SetKleiPinkStyle().AddOnRealize(go => this.defaultButton = go);
            defaultButton.OnClick += source => toggleDefault();
            defaultButton.AddOnRealize(go =>
            {
                defaultAccessRow = go;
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
                Margin = new RectOffset(5, 0, 0, 0),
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

        internal void SetControls(bool hasSelection, bool editing)
        {
            if (createButton != null)
                PButton.SetButtonEnabled(createButton, !editing);
            if (deleteButton != null)
                PButton.SetButtonEnabled(deleteButton, hasSelection && !editing);
            if (renameButton != null)
                PButton.SetButtonEnabled(renameButton, hasSelection && !editing);
            if (detailsButton != null)
                detailsButton.SetActive(hasSelection);
        }

        internal void SetDefaultAccessVisible(bool visible)
        {
            if (defaultAccessRow != null)
                defaultAccessRow.SetActive(visible);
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
