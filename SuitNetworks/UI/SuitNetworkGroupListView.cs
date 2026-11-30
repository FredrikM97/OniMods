using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;

namespace SuitNetworks
{
    internal sealed class SuitNetworkGroupListView
    {
        private const float GroupRowHeight = 44;

        private readonly System.Action<string> onSelected;
        private readonly System.Func<Dictionary<string, int>> getStationCounts;
        private readonly System.Action<GameObject> onRenameFieldCreated;
        private readonly System.Action onRenameSubmitted;
        private readonly System.Action onRenameCancelled;
        private readonly Dictionary<string, GameObject> rowsById = new Dictionary<string, GameObject>();
        private readonly List<GameObject> rows = new List<GameObject>();

        private static ColorStyleSetting selectedRowStyle;
        private GameObject listContents;

        internal SuitNetworkGroupListView(System.Action<string> onSelected,
            System.Func<Dictionary<string, int>> getStationCounts,
            System.Action<GameObject> onRenameFieldCreated, System.Action onRenameSubmitted,
            System.Action onRenameCancelled)
        {
            this.onSelected = onSelected;
            this.getStationCounts = getStationCounts;
            this.onRenameFieldCreated = onRenameFieldCreated;
            this.onRenameSubmitted = onRenameSubmitted;
            this.onRenameCancelled = onRenameCancelled;
        }

        internal PPanel Build()
        {
            var listBuilder = new PPanel("Networks")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => listContents = go);
            var scroll = new PScrollPane("NetworksScroll")
            {
                Child = listBuilder,
                ScrollVertical = true,
                FlexSize = Vector2.one,
                TrackSize = 12
            }.AddOnRealize(SuitNetworkUI.AddStencilViewportMask);
            var heading = new PLabel("NetworksHeading")
            {
                Text = "Groups",
                FlexSize = new Vector2(1, 0)
            }.SetKleiPinkColor();

            return new PPanel("NetworkListPanel")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = new Vector2(0.34f, 1)
            }.AddChild(heading).AddChild(scroll)
             .AddOnRealize(go =>
             {
                 SuitNetworkUI.SetFlexWidth(go, 0.34f);
                 SuitNetworkUI.AddPanelFrame(go);
             });
        }

        internal void Refresh(string selectedId, string renamingId)
        {
            if (listContents == null)
                return;

            SuitNetworkUI.ClearRows(rows);
            rowsById.Clear();
            IReadOnlyList<SuitNetwork> networks = SuitNetworkManager.Instance.Networks;
            if (networks.Count > 0)
            {
                Dictionary<string, int> stationCounts = getStationCounts();
                foreach (SuitNetwork network in networks)
                {
                    stationCounts.TryGetValue(network.Id, out int count);
                    AddRow(network, renamingId, count);
                }
            }
            if (rows.Count == 0)
                SuitNetworkUI.AddMessage(listContents, rows, "No groups yet.");
            UpdateSelection(selectedId);
        }

        internal void UpdateSelection(string selectedId)
        {
            foreach (KeyValuePair<string, GameObject> row in rowsById)
            {
                KImage image = row.Value.GetComponent<KImage>();
                if (image == null)
                    continue;
                image.colorStyleSetting = row.Key == selectedId
                    ? GetSelectedRowStyle()
                    : PUITuning.Colors.ButtonBlueStyle;
                image.ApplyColorStyleSetting();
            }
        }

        private void AddRow(SuitNetwork network, string renamingId, int stationCount)
        {
            GameObject rowObject;
            if (network.Id == renamingId)
            {
                var nameField = new PTextField("RenameNetwork_" + network.Id)
                {
                    PlaceholderText = "Group name",
                    FlexSize = new Vector2(1, 0),
                    MinWidth = 150
                }.SetKleiBlueStyle().AddOnRealize(go =>
                {
                    onRenameFieldCreated(go);
                    ApplySelectedStyle(go);
                    SuitNetworkUI.SetFixedHeight(go, GroupRowHeight);
                    TMP_InputField input = go.GetComponent<TMP_InputField>();
                    if (input != null)
                    {
                        input.onSubmit.AddListener(_ => onRenameSubmitted());
                        input.onEndEdit.AddListener(_ =>
                        {
                            if (!Input.GetKeyDown(KeyCode.Escape))
                                onRenameSubmitted();
                        });
                        go.AddComponent<SuitNetworkRenameEscapeHandler>()
                            .SetCancelAction(onRenameCancelled);
                    }
                    SuitNetworkUI.SetNameFieldText(go, network.Name);
                });
                rowObject = nameField.Build();
            }
            else
            {
                var row = new PButton("Network_" + network.Id)
                {
                    Text = network.Name + " (" + stationCount + (stationCount == 1 ? " dock)" : " docks)"),
                    FlexSize = new Vector2(1, 0)
                };
                row.SetKleiBlueStyle();
                row.OnClick += source => onSelected(network.Id);
                rowObject = row.Build();
                SuitNetworkUI.SetFixedHeight(rowObject, GroupRowHeight);
                rowsById[network.Id] = rowObject;
            }
            SuitNetworkUI.AddRow(listContents, rows, rowObject);
        }

        private static void ApplySelectedStyle(GameObject row)
        {
            KImage image = row.GetComponent<KImage>();
            if (image == null)
                return;

            image.colorStyleSetting = GetSelectedRowStyle();
            image.ApplyColorStyleSetting();
        }

        private static ColorStyleSetting GetSelectedRowStyle()
        {
            if (selectedRowStyle == null)
            {
                selectedRowStyle = ScriptableObject.CreateInstance<ColorStyleSetting>();
                selectedRowStyle.activeColor = new Color32(53, 121, 137, 255);
                selectedRowStyle.inactiveColor = new Color32(42, 99, 115, 255);
                selectedRowStyle.hoverColor = new Color32(68, 145, 159, 255);
                selectedRowStyle.disabledActiveColor = new Color32(42, 99, 115, 255);
                selectedRowStyle.disabledColor = new Color32(35, 76, 88, 255);
                selectedRowStyle.disabledhoverColor = new Color32(68, 145, 159, 255);
            }
            return selectedRowStyle;
        }

        internal sealed class SuitNetworkRenameEscapeHandler : MonoBehaviour
        {
            private System.Action cancel;

            internal void SetCancelAction(System.Action cancel)
            {
                this.cancel = cancel;
            }

            private void Update()
            {
                if (cancel != null && Input.GetKeyDown(KeyCode.Escape))
                    cancel();
            }
        }
    }
}
