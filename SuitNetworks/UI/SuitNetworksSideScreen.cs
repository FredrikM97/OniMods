using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;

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
        private const int MaxDropdownRows = 4;

        internal static event System.Action NetworkManagerClosed;

        private SuitDockAssignment assignment;
        private GameObject networkComboObject;
        private GameObject mainView;
        private List<SuitNetworkOption> networkOptions;
        private string displayedGroupId;

        internal static void Register(DetailsScreen screen, List<DetailsScreen.SideScreenRef> sideScreens)
        {
            foreach (DetailsScreen.SideScreenRef reference in sideScreens)
            {
                if (reference.screenPrefab is SuitNetworksSideScreen ||
                    string.Equals(reference.name, "Suit Networks", StringComparison.Ordinal))
                    return;
            }

            DetailsScreen.SideScreenRef templateRef = default(DetailsScreen.SideScreenRef);
            bool foundTemplate = false;
            foreach (DetailsScreen.SideScreenRef reference in sideScreens)
            {
                if (reference.screenPrefab is SingleCheckboxSideScreen)
                {
                    templateRef = reference;
                    foundTemplate = true;
                    break;
                }
            }
            if (!foundTemplate)
                return;

            GameObject container = new GameObject("Suit Networks UI Prefab");
            container.SetActive(false);
            container.transform.SetParent(screen.transform, false);
            var prefab = new PPanel("Suit Networks") { FlexSize = new Vector2(1, 0) }.Build();
            prefab.transform.SetParent(container.transform, false);
            var content = prefab.AddComponent<SuitNetworksSideScreen>();
            sideScreens.Add(new DetailsScreen.SideScreenRef
            {
                name = "Suit Networks",
                screenPrefab = content,
                offset = templateRef.offset,
                tab = templateRef.tab
            });
        }

        public override bool IsValidForTarget(GameObject candidate)
        {
            return candidate != null && candidate.GetComponent<SuitDockAssignment>() != null;
        }

        public override void SetTarget(GameObject candidate)
        {
            assignment = candidate.GetComponent<SuitDockAssignment>();
            Refresh();
        }

        public override void ClearTarget()
        {
            assignment = null;
            base.ClearTarget();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            NetworkManagerClosed += Refresh;
        }

        protected override void OnCleanUp()
        {
            NetworkManagerClosed -= Refresh;
            base.OnCleanUp();
        }

        internal static void Reset()
        {
            NetworkManagerClosed = null;
        }

        public override string GetTitle()
        {
            return "Suit Networks";
        }

        public override int GetSideScreenSortOrder()
        {
            return int.MaxValue;
        }

        private void OnNetworkChanged(GameObject source, SuitNetworkOption option)
        {
            if (assignment == null)
                return;
            assignment.SetGroup(option == null ? null : option.Id);
            displayedGroupId = assignment.GroupId ?? "";
        }

        private void Refresh()
        {
            if (assignment == null)
                return;

            IReadOnlyList<SuitNetwork> networks = SuitNetworkManager.Instance.Networks;
            string assignedId = assignment.GroupId ?? "";
            bool sameOptions = networkOptions != null && networkOptions.Count == networks.Count + 1;
            for (int i = 0; sameOptions && i < networks.Count; i++)
            {
                SuitNetworkOption previousOption = networkOptions[i + 1];
                sameOptions = previousOption.Id == networks[i].Id && previousOption.Name == networks[i].Name;
            }
            if (sameOptions && displayedGroupId == assignedId && networkComboObject != null)
                return;

            var items = new List<SuitNetworkOption>
            {
                new SuitNetworkOption { Id = "", Name = "Unassigned" }
            };
            foreach (SuitNetwork network in networks)
                items.Add(new SuitNetworkOption { Id = network.Id, Name = network.Name });

            SuitNetworkOption selected = items.Find(option => option.Id == assignedId);
            var comboBuilder = new PComboBox<SuitNetworkOption>("AssignedNetwork")
            {
                Content = items,
                InitialItem = selected,
                ToolTip = "Choose a shared group for this dock. Groups can be used across all suit types.",
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = MaxDropdownRows
            };
            comboBuilder.OnOptionSelected += OnNetworkChanged;
            if (mainView == null)
            {
                mainView = new PPanel("SuitNetworkMain")
                {
                    Direction = PanelDirection.Horizontal,
                    Alignment = TextAnchor.MiddleCenter,
                    Margin = new RectOffset(8, 8, 6, 6),
                    FlexSize = new Vector2(1, 0)
                }.AddChild(comboBuilder.AddOnRealize(go => networkComboObject = go)).Build();
                mainView.transform.SetParent(transform, false);
                networkOptions = items;
                displayedGroupId = assignedId;
                return;
            }

            GameObject previous = networkComboObject;
            networkComboObject = comboBuilder.Build();
            networkComboObject.transform.SetParent(mainView.transform, false);
            if (previous != null)
            {
                previous.SetActive(false);
                Destroy(previous);
            }
            networkOptions = items;
            displayedGroupId = assignedId;
        }

        internal static void NotifyNetworkManagerClosed()
        {
            NetworkManagerClosed?.Invoke();
        }

    }
}
