using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkOption : IListableOption
    {
        internal string Id;
        internal string Name;

        public string GetProperName()
        {
            return Name;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    internal sealed class SuitNetworksSideScreen : SideScreenContent
    {
        private SuitDockAssignment target;
        private PComboBox<SuitNetworkOption> networkCombo;
        private PTextField nameField;
        private PButton createButton;
        private PButton renameButton;
        private PButton deleteButton;
        private PCheckBox defaultCheckbox;
        private GameObject nameFieldObject;
        private GameObject defaultCheckboxObject;
        private GameObject panel;

        internal static void Register(DetailsScreen screen, List<DetailsScreen.SideScreenRef> sideScreens)
        {
            GameObject container = new GameObject("Suit Networks UI Prefab");
            container.SetActive(false);
            container.transform.SetParent(screen.transform, false);
            var prefab = new PPanel("Suit Networks") { FlexSize = new Vector2(1, 0) }.Build();
            prefab.transform.SetParent(container.transform, false);
            var content = prefab.AddComponent<SuitNetworksSideScreen>();
            SideScreenContent template = null;
            foreach (var reference in sideScreens)
            {
                if (reference.screenPrefab is SingleCheckboxSideScreen)
                {
                    template = reference.screenPrefab;
                    break;
                }
            }
            if (template != null)
                sideScreens.Add(new DetailsScreen.SideScreenRef
                {
                    name = "Suit Networks",
                    screenPrefab = content,
                    offset = ((DetailsScreen.SideScreenRef)sideScreens.Find(r => r.screenPrefab == template)).offset,
                    tab = ((DetailsScreen.SideScreenRef)sideScreens.Find(r => r.screenPrefab == template)).tab
                });
        }

        public override bool IsValidForTarget(GameObject candidate)
        {
            return candidate != null && candidate.GetComponent<SuitDockAssignment>() != null;
        }

        public override void SetTarget(GameObject candidate)
        {
            target = candidate.GetComponent<SuitDockAssignment>();
            Build();
            Refresh();
        }

        public override void ClearTarget()
        {
            target = null;
        }

        public override string GetTitle()
        {
            return "Suit Networks";
        }

        public override int GetSideScreenSortOrder()
        {
            return int.MinValue;
        }

        private void Build()
        {
            if (panel != null)
                return;
            nameField = new PTextField("NetworkName")
            {
                PlaceholderText = "Network name",
                FlexSize = new Vector2(1, 0),
                MinWidth = 180
            }.AddOnRealize(go => nameFieldObject = go);
            createButton = new PButton("CreateNetwork") { Text = "Create", FlexSize = new Vector2(0, 0) };
            createButton.OnClick += OnCreate;
            renameButton = new PButton("RenameNetwork") { Text = "Rename" };
            renameButton.OnClick += OnRename;
            deleteButton = new PButton("DeleteNetwork") { Text = "Delete" };
            deleteButton.OnClick += OnDelete;
            defaultCheckbox = new PCheckBox("AllowEveryone")
            {
                Text = "Allow everyone by default",
                ToolTip = "When unchecked, duplicants are denied unless they have an Allow override.",
                DynamicSize = true,
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => defaultCheckboxObject = go);
            defaultCheckbox.OnChecked += OnDefaultChanged;

            networkCombo = new PComboBox<SuitNetworkOption>("SuitNetwork")
            {
                ToolTip = "Select the shared suit network assigned to this dock.",
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = 8
            };
            networkCombo.OnOptionSelected += OnNetworkChanged;

            var panelBuilder = new PPanel("Controls")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                Margin = new RectOffset(8, 8, 4, 4)
            }.AddChild(networkCombo).AddChild(nameField).AddChild(createButton).AddChild(renameButton)
             .AddChild(deleteButton).AddChild(defaultCheckbox);
            panel = panelBuilder.Build();
            panel.transform.SetParent(gameObject.transform, false);
        }

        private void OnCreate(GameObject source)
        {
            string name = nameFieldObject == null ? "Suit Network" : PTextField.GetText(nameFieldObject);
            SuitNetwork network = SuitNetworkManager.Instance.Create(target.SuitType, name);
            target.SetGroup(network.Id);
            Refresh();
        }

        private void OnRename(GameObject source)
        {
            if (target != null)
            {
                SuitNetwork network = SuitNetworkManager.Instance.Get(target.SuitType, target.GroupId);
                if (network != null)
                    SuitNetworkManager.Instance.Rename(target.SuitType, network.Id,
                        nameFieldObject == null ? network.Name : PTextField.GetText(nameFieldObject));
            }
            Refresh();
        }

        private void OnDelete(GameObject source)
        {
            if (target != null)
            {
                SuitNetwork network = SuitNetworkManager.Instance.Get(target.SuitType, target.GroupId);
                if (network != null)
                    SuitNetworkManager.Instance.Delete(target.SuitType, network.Id);
                target.SetGroup(null);
            }
            Refresh();
        }

        private void OnNetworkChanged(GameObject source, SuitNetworkOption option)
        {
            target.SetGroup(option == null ? null : option.Id);
            Refresh();
        }

        private void OnDefaultChanged(GameObject source, int state)
        {
            if (target == null)
                return;
            SuitNetwork network = SuitNetworkManager.Instance.Get(target.SuitType, target.GroupId);
            if (network != null)
                SuitNetworkManager.Instance.SetDefaultPermission(target.SuitType, network.Id,
                    state == PCheckBox.STATE_CHECKED ? SuitPermission.Allow : SuitPermission.Disallow);
        }

        private void Refresh()
        {
            if (target == null || panel == null)
                return;

            var items = new List<SuitNetworkOption>();
            items.Add(new SuitNetworkOption { Id = "", Name = "Unassigned" });
            foreach (SuitNetwork network in SuitNetworkManager.Instance.NetworksFor(target.SuitType))
                items.Add(new SuitNetworkOption { Id = network.Id, Name = network.Name });
            networkCombo.Content = items;

            string groupId = target.GroupId;
            SuitNetworkOption selected = null;
            foreach (SuitNetworkOption option in items)
            {
                if (option.Id == (groupId ?? ""))
                {
                    selected = option;
                    break;
                }
            }
            networkCombo.InitialItem = selected;
            SuitNetwork selectedGroup = SuitNetworkManager.Instance.Get(target.SuitType, groupId);
            if (selectedGroup != null)
            {
                if (defaultCheckboxObject != null)
                    PCheckBox.SetCheckState(defaultCheckboxObject,
                        selectedGroup.DefaultPermission == SuitPermission.Allow ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED);
            }
            else
            {
                if (defaultCheckboxObject != null)
                    PCheckBox.SetCheckState(defaultCheckboxObject, PCheckBox.STATE_CHECKED);
            }
        }
    }
}
