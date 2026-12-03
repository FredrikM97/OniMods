using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;

namespace SuitNetworks
{
    internal sealed class SuitNetworkManagerDialog
    {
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
        private bool renameErrorOpen;

        private SuitNetworkManagerDialog(string selectedNetworkId, System.Action onClosed)
        {
            this.selectedNetworkId = selectedNetworkId;
            this.onClosed = onClosed;
        }

        internal static void Toggle(string selectedNetworkId, System.Action onClosed)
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
                new SuitNetworkManagerDialog(selectedNetworkId, onClosed).Show();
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

        internal static void Reset()
        {
            activeDialogWindow = null;
            managerOpenOrOpening = false;
        }

        private void Show()
        {
            IReadOnlyList<SuitNetwork> networks = SuitNetworkManager.Instance.Networks;
            if (string.IsNullOrEmpty(selectedNetworkId) || networks.Count == 0)
                selectedNetworkId = networks.Count == 0 ? null : networks[0].Id;

            detailsPanel = new SuitNetworkDetailsPanel();
            groupListView = new SuitNetworkGroupListView(
                SelectNetwork, detailsPanel.GetDockCounts,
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
            RefreshNetworkList();
            RefreshSelectedNetwork();
        }

        private void SelectNetwork(string networkId)
        {
            if (renamingNetworkId != null)
            {
                renamingNetworkId = null;
                renameField = null;
                RefreshNetworkList();
            }
            selectedNetworkId = networkId;
            detailsPanel.ClearFilter();
            groupListView.UpdateSelection(selectedNetworkId);
            RefreshSelectedNetwork();
        }

        private void RefreshSelectedNetwork()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            toolbar.SetSelection(network, renamingNetworkId != null);
            SetDetailsTab(network != null && showingDocks);
            detailsPanel.SetNetwork(network == null ? null : network.Id, showingDocks);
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
            detailsPanel.RefreshVisibleTab(showingDocks);
        }

        private void ToggleDefaultPermission()
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            if (network == null)
                return;
            SuitNetworkManager.Instance.SetDefaultPermission(network.Id, network.DefaultPermission == SuitPermission.Allow
                ? SuitPermission.Disallow
                : SuitPermission.Allow);
            toolbar.SetDefaultPermission(network.DefaultPermission);
            detailsPanel.UpdateDefaultPermission(network);
        }

        private void BeginRename()
        {
            if (SuitNetworkManager.Instance.Get(selectedNetworkId) == null)
                return;
            renamingNetworkId = selectedNetworkId;
            RefreshNetworkList();
            toolbar.SetSelection(SuitNetworkManager.Instance.Get(selectedNetworkId), true);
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
            toolbar.SetSelection(SuitNetworkManager.Instance.Get(selectedNetworkId), false);
            RefreshNetworkList();
        }

        private void ConfirmRename()
        {
            if (renamingNetworkId == null || renameErrorOpen)
                return;
            if (!SuitNetworkManager.Instance.TryRename(renamingNetworkId, PTextField.GetText(renameField),
                out string error))
            {
                ShowRenameError(error);
                return;
            }
            CancelRename();
        }

        private void ShowRenameError(string message)
        {
            renameErrorOpen = true;
            var error = new PDialog("InvalidSuitGroupName")
            {
                Title = "Invalid group name",
                Parent = PDialog.GetParentObject(),
                Size = new Vector2(460, 220),
                MaxSize = new Vector2(620, 360)
            };
            error.Body.AddChild(new PLabel("RenameErrorMessage")
            {
                Text = message,
                FlexSize = new Vector2(1, 0)
            });
            error.AddButton("ok", "OK", null, null, null);
            error.DialogClosed = _ =>
            {
                renameErrorOpen = false;
                FocusRenameField();
            };
            error.Show();
        }

        private void RefreshNetworkList()
        {
            if (groupListView != null)
                groupListView.Refresh(selectedNetworkId, renamingNetworkId);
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

            SuitNetwork created = SuitNetworkManager.Instance.Create("Suit Group");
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
                    SuitNetworkManager.Instance.Delete(networkId);
                    renamingNetworkId = null;
                    renameField = null;
                    IReadOnlyList<SuitNetwork> networks = SuitNetworkManager.Instance.Networks;
                    selectedNetworkId = networks.Count == 0 ? null : networks[0].Id;
                    detailsPanel.ClearFilter();
                    RefreshNetworkList();
                    RefreshSelectedNetwork();
                }
            };
            confirm.Show();
        }

    }
}
