using System.Collections.Generic;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SuitNetworks
{
    internal sealed class SuitNetworkDetailsPanel
    {
        private readonly SuitNetworkDuplicantAccessView duplicants = new SuitNetworkDuplicantAccessView();
        private readonly SuitNetworkDockListView docks = new SuitNetworkDockListView();

        private GameObject emptyMessage;
        private GameObject detailsContent;
        private GameObject panelRoot;
        private string networkId;
        private bool duplicantsDirty;

        internal PPanel Build()
        {
            var viewHost = new PPanel("DetailsViewHost")
            {
                Direction = PanelDirection.Vertical,
                FlexSize = Vector2.one
            }.AddChild(duplicants.Build()).AddChild(docks.Build())
             .AddOnRealize(LockViewHostLayout);

            var emptyMessage = new PLabel("EmptyNetworkDetails")
            {
                Text = "Create a group or select one from the list.",
                FlexSize = new Vector2(1, 0)
            }.AddOnRealize(go => this.emptyMessage = go).SetKleiPinkColor();

            var details = new PPanel("NetworkDetailsContent")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 5,
                FlexSize = Vector2.one
            }.AddOnRealize(go => detailsContent = go)
             .AddChild(viewHost);

            return new PPanel("NetworkDetailsPanel")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = new Vector2(0.66f, 1)
            }.AddChild(emptyMessage).AddChild(details)
             .AddOnRealize(AddPanelFrame);
        }

        internal void SetNetwork(string selectedNetworkId, bool showingDocks)
        {
            SuitNetwork network = SuitNetworkManager.Instance.Get(selectedNetworkId);
            bool hasNetwork = network != null;
            networkId = hasNetwork ? network.Id : null;
            duplicantsDirty = true;
            if (emptyMessage != null)
                emptyMessage.SetActive(!hasNetwork);
            if (detailsContent != null)
                detailsContent.SetActive(hasNetwork);

            if (hasNetwork)
                RefreshVisibleTab(showingDocks);
        }

        internal void SetTab(bool showingDocks)
        {
            if (duplicants.Section != null)
                duplicants.Section.SetActive(!showingDocks);
            if (docks.Section != null)
                docks.Section.SetActive(showingDocks);
            SuitNetworkPanelScrollForwarder forwarder = panelRoot == null
                ? null
                : panelRoot.GetComponent<SuitNetworkPanelScrollForwarder>();
            if (forwarder != null)
                forwarder.SetScrollTarget(showingDocks ? docks.ScrollRect : duplicants.ScrollRect);
        }

        internal void RefreshVisibleTab(bool showingDocks)
        {
            if (networkId == null)
                return;
            if (showingDocks)
                docks.Refresh(networkId);
            else if (duplicantsDirty)
            {
                duplicants.Refresh(networkId);
                duplicantsDirty = false;
            }
        }

        internal void ClearFilter()
        {
            duplicants.ClearFilter();
        }

        internal void UpdateDefaultPermission(SuitNetwork network)
        {
            if (!duplicantsDirty)
                duplicants.UpdateDefaultPermission(network);
        }

        internal Dictionary<string, int> GetDockCounts()
        {
            return docks.GetStationCounts();
        }

        private void AddPanelFrame(GameObject panel)
        {
            panelRoot = panel;
            SuitNetworkUI.SetFlexWidth(panel, 0.66f);
            SuitNetworkUI.AddClippedPanelFrame(panel);
        }

        private static void LockViewHostLayout(GameObject viewHost)
        {
            BoxLayoutGroup layout = viewHost.GetComponent<BoxLayoutGroup>();
            if (layout != null)
                layout.enabled = false;

            LayoutElement sizing = viewHost.GetComponent<LayoutElement>();
            if (sizing == null)
                sizing = viewHost.AddComponent<LayoutElement>();
            sizing.flexibleWidth = 1;
            sizing.flexibleHeight = 1;
        }
    }
}
