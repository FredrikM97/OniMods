using System;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;

namespace SuitNetworks
{
    internal sealed class SuitNetworkManagerDialog
    {
        private readonly SuitNetworkScreenModel model;
        private readonly System.Action onClosed;
        private SuitNetworkGroupListView groupListView;
        private SuitNetworkDetailsPanel detailsPanel;
        private SuitNetworkManagerToolbar toolbar;
        private static GameObject activeDialogWindow;
        private static bool managerOpenOrOpening;

        private string selectedNetworkId;
        private string renamingNetworkId;
        private GameObject renameField;
        private GameObject dialogWindow;
        private bool showingDocks;

        private SuitNetworkManagerDialog(SuitNetworkScreenModel model, string selectedNetworkId, System.Action onClosed)
        {
            this.model = model;
            this.selectedNetworkId = selectedNetworkId;
            this.onClosed = onClosed;
        }

        internal static void Toggle(SuitNetworkScreenModel model, string selectedNetworkId, System.Action onClosed)
        {
            if (managerOpenOrOpening)
            {
                KScreen screen = activeDialogWindow == null
                    ? null
                    : activeDialogWindow.GetComponent<KScreen>();
                if (screen != null && screen.IsActive())
                    screen.Deactivate();
                return;
            }

            activeDialogWindow = null;
            managerOpenOrOpening = true;
            try
            {
                new SuitNetworkManagerDialog(model, selectedNetworkId, onClosed).Show();
            }
            catch
            {
                if (activeDialogWindow == null || !activeDialogWindow.activeInHierarchy)
                    managerOpenOrOpening = false;
                throw;
            }
        }

        internal static bool IsOpen
        {
            get { return managerOpenOrOpening; }
        }

        private void Show()
        {
            if (string.IsNullOrEmpty(selectedNetworkId) || model.Networks.Count == 0)
                selectedNetworkId = model.Networks.Count == 0 ? null : model.Networks[0].Id;

            detailsPanel = new SuitNetworkDetailsPanel(model);
            groupListView = new SuitNetworkGroupListView(
                model, SelectNetwork, detailsPanel.GetDockCount,
                go => renameField = go, ConfirmRename, CancelRename);
            PPanel networkListPanel = groupListView.Build();
            var body = new PPanel("ManagerBody")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 12,
                FlexSize = Vector2.one
            }.AddChild(networkListPanel).AddChild(detailsPanel.Build());
            toolbar = new SuitNetworkManagerToolbar(
                CreateNetwork,
                DeleteSelectedNetwork,
                BeginRename,
                ToggleDefaultPermission,
                ToggleDetailsView);
            PPanel actionBar = toolbar.Build();

            var dialog = new PDialog("SuitNetworkManager")
            {
                Title = "Suit Groups",
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(820, 600),
                MaxSize = new Vector2(820, 780),
                Draggable = true,
                RoundToNearestEven = true
            };
            dialog.Body.Direction = PanelDirection.Vertical;
            dialog.Body.Alignment = TextAnchor.UpperLeft;
            dialog.Body.Spacing = 8;
            dialog.Body.AddChild(body).AddChild(actionBar);
            dialog.AddOnRealize(go =>
            {
                dialogWindow = go;
                activeDialogWindow = go;
                toolbar.AttachToDialog(go);
            });
            dialog.AddButton("done", "Done", null, null, null);
            dialog.DialogClosed = OnDialogClosed;
            dialog.Show();
            SetRenameControls(false);
            SetDetailsTab(showingDocks);
            RefreshNetworkList();
            RefreshSelectedNetwork();
        }

        private void SelectNetwork(string networkId)
        {
            if (renamingNetworkId != null)
            {
                renamingNetworkId = null;
                renameField = null;
                SetRenameControls(false);
                RefreshNetworkList();
            }
            selectedNetworkId = networkId;
            detailsPanel.ClearFilter();
            SetRenameControls(false);
            groupListView.UpdateSelection(selectedNetworkId);
            RefreshSelectedNetwork();
        }

        private void RefreshSelectedNetwork()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            bool hasNetwork = network != null;
            if (!hasNetwork)
            {
                toolbar.SetDefaultAccessVisible(false);
                SetRenameControls(false);
                SetDetailsTab(false);
                detailsPanel.SetNetwork(null);
                return;
            }

            SetRenameControls(renamingNetworkId != null);
            toolbar.SetDefaultAccessVisible(true);
            toolbar.SetDefaultPermission(network.DefaultPermission);
            SetDetailsTab(showingDocks);
            detailsPanel.SetNetwork(network.Id);
        }

        private void SetDetailsTab(bool showDocks)
        {
            showingDocks = showDocks;
            detailsPanel.SetTab(showDocks);
            toolbar.SetDetailsTab(showDocks);
        }

        private void ToggleDetailsView()
        {
            SetDetailsTab(!showingDocks);
            if (showingDocks)
                RefreshStations();
        }

        private void ToggleDefaultPermission()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            if (network == null)
                return;
            SetDefaultPermission(network.DefaultPermission == SuitPermission.Allow
                ? SuitPermission.Disallow
                : SuitPermission.Allow);
        }

        private void SetDefaultPermission(SuitPermission permission)
        {
            if (string.IsNullOrEmpty(selectedNetworkId))
                return;
            model.SetDefaultPermission(selectedNetworkId, permission);
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            if (network == null)
                return;
            toolbar.SetDefaultPermission(network.DefaultPermission);
            detailsPanel.UpdateDefaultPermission(network);
        }

        private void BeginRename()
        {
            if (SuitNetworkManager.Instance.Get(selectedNetworkId) == null)
                return;
            renamingNetworkId = selectedNetworkId;
            RefreshNetworkList();
            SetRenameControls(true);
            FocusRenameField();
        }

        private void FocusRenameField()
        {
            TMP_InputField input = renameField == null ? null : renameField.GetComponent<TMP_InputField>();
            if (input != null)
            {
                input.Select();
                input.ActivateInputField();
                input.selectionAnchorPosition = 0;
                input.selectionFocusPosition = input.text.Length;
            }
        }

        private void CancelRename()
        {
            if (renamingNetworkId == null)
                return;
            renamingNetworkId = null;
            renameField = null;
            SetRenameControls(false);
            RefreshNetworkList();
        }

        private void ConfirmRename()
        {
            if (renamingNetworkId == null)
                return;
            string name = PTextField.GetText(renameField);
            model.RenameNetwork(renamingNetworkId, name);
            renamingNetworkId = null;
            renameField = null;
            SetRenameControls(false);
            RefreshNetworkList();
            RefreshSelectedNetwork();
        }

        private void SetRenameControls(bool editing)
        {
            bool hasSelection = SuitNetworkManager.Instance.Get(selectedNetworkId) != null;
            toolbar.SetControls(hasSelection, editing);
        }

        private void RefreshNetworkList()
        {
            if (groupListView != null)
                groupListView.Refresh(selectedNetworkId, renamingNetworkId);
        }

        private void RefreshStations()
        {
            detailsPanel.RefreshDocks(selectedNetworkId);
        }

        private void OnDialogClosed(string action)
        {
            if (activeDialogWindow == dialogWindow)
            {
                activeDialogWindow = null;
                managerOpenOrOpening = false;
            }
            onClosed();
        }

        private void CreateNetwork()
        {
            if (renamingNetworkId != null)
                return;

            SuitNetwork created = model.CreateNetwork("Suit Group");
            selectedNetworkId = created.Id;
            detailsPanel.ClearFilter();
            renamingNetworkId = created.Id;
            RefreshNetworkList();
            RefreshSelectedNetwork();
            FocusRenameField();
        }

        private void DeleteSelectedNetwork()
        {
            if (!string.IsNullOrEmpty(selectedNetworkId))
                ShowDeleteConfirmation(selectedNetworkId);
        }

        private void ShowDeleteConfirmation(string networkId)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(networkId);
            if (network == null)
            {
                selectedNetworkId = null;
                RefreshNetworkList();
                RefreshSelectedNetwork();
                return;
            }

            var confirm = new PDialog("ConfirmDeleteSuitNetwork")
            {
                Title = "Delete suit group?",
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(460, 220),
                MaxSize = new Vector2(620, 360)
            };
            confirm.Body.AddChild(new PLabel("DeleteNetworkMessage")
            {
                Text = "Delete \"" + network.Name + "\"? Docks assigned to it will become unassigned.",
                FlexSize = new Vector2(1, 0)
            });
            confirm.AddButton("cancel", "Cancel", null, null, null)
                .AddButton("confirm", "Delete", null, null, null);
            confirm.DialogClosed = key =>
            {
                if (key == "confirm")
                {
                    model.DeleteNetwork(networkId);
                    renamingNetworkId = null;
                    renameField = null;
                    selectedNetworkId = model.Networks.Count == 0 ? null : model.Networks[0].Id;
                    detailsPanel.ClearFilter();
                    SetRenameControls(false);
                    RefreshNetworkList();
                    RefreshSelectedNetwork();
                }
            };
            confirm.Show();
        }

    }
}
