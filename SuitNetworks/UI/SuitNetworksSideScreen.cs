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

        private SuitDockAssignment target;
        private SuitNetworkScreenModel model;
        private GameObject networkComboObject;
        private GameObject mainView;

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
            target = candidate.GetComponent<SuitDockAssignment>();
            model = new SuitNetworkScreenModel(target);
            Build();
            Refresh();
        }

        public override void ClearTarget()
        {
            target = null;
            model = null;
            base.ClearTarget();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            NetworkManagerClosed += OnNetworkManagerClosed;
        }

        protected override void OnCleanUp()
        {
            NetworkManagerClosed -= OnNetworkManagerClosed;
            base.OnCleanUp();
        }

        public override string GetTitle()
        {
            return "Suit Networks";
        }

        public override int GetSideScreenSortOrder()
        {
            return int.MaxValue;
        }

        private void Build()
        {
            if (mainView != null)
                return;

            var mainBuilder = new PPanel("SuitNetworkMain")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleCenter,
                Margin = new RectOffset(8, 8, 6, 6),
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => mainView = go);

            var networkCombo = new PComboBox<SuitNetworkOption>("AssignedNetwork")
            {
                ToolTip = GetGroupTooltip(),
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = MaxDropdownRows
            }.AddOnRealize(go => networkComboObject = go);
            networkCombo.OnOptionSelected += OnNetworkChanged;

            GameObject root = mainBuilder.AddChild(networkCombo).Build();
            root.transform.SetParent(gameObject.transform, false);
        }

        private void OnNetworkChanged(GameObject source, SuitNetworkOption option)
        {
            if (model == null)
                return;
            model.AssignNetwork(option == null ? null : option.Id);
            Refresh();
        }

        private void Refresh()
        {
            if (model == null || mainView == null)
                return;

            var items = new List<SuitNetworkOption>
            {
                new SuitNetworkOption { Id = "", Name = "Unassigned" }
            };
            foreach (SuitNetwork network in model.Networks)
                items.Add(new SuitNetworkOption { Id = network.Id, Name = network.Name });

            string assignedId = model.AssignedNetworkId ?? "";
            SuitNetworkOption selected = items.Find(option => option.Id == assignedId);
            var comboBuilder = new PComboBox<SuitNetworkOption>("AssignedNetwork")
            {
                Content = items,
                InitialItem = selected,
                ToolTip = GetGroupTooltip(),
                DynamicSize = true,
                FlexSize = new Vector2(1, 0),
                MaxRowsShown = MaxDropdownRows
            };
            comboBuilder.OnOptionSelected += OnNetworkChanged;
            networkComboObject = ReplaceCombo(networkComboObject, comboBuilder);

        }

        internal static void NotifyNetworkManagerClosed()
        {
            if (NetworkManagerClosed != null)
                NetworkManagerClosed();
        }

        private void OnNetworkManagerClosed()
        {
            Refresh();
        }

        private static GameObject ReplaceCombo(GameObject previous, PComboBox<SuitNetworkOption> replacement)
        {
            GameObject next = replacement.Build();
            if (previous != null)
            {
                Transform parent = previous.transform.parent;
                int siblingIndex = previous.transform.GetSiblingIndex();
                next.transform.SetParent(parent, false);
                next.transform.SetSiblingIndex(siblingIndex);
                Destroy(previous);
            }
            return next;
        }

        private static string GetGroupTooltip()
        {
            return "Choose a shared group for this dock. Groups can be used across all suit types.";
        }

    }
}
