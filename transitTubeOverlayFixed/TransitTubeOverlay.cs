using System.Collections.Generic;
using UnityEngine;

namespace TransitTubeOverlay
{
    public class TransitTubeOverlay : OverlayModes.Mode
    {
        public static readonly List<Tag> TargetIDs = new List<Tag>
        {
            "TravelTube",
            "TravelTubeEntrance",
            "TravelTubeWallBridge"
        };

        private UniformGrid<SaveLoadRoot> partition;
        private HybridListHashSet<SaveLoadRoot> layerTargets = new HybridListHashSet<SaveLoadRoot>();
        private readonly HashSet<SaveLoadRoot> visibleRoots = new HashSet<SaveLoadRoot>();
        private int overlayLayer;
        private int cameraLayerMask;

        public static readonly HashedString ID = new HashedString("TransitTube");
        public override string GetSoundName() => "SuitRequired";

        public TransitTubeOverlay()
        {
            this.overlayLayer = LayerMask.NameToLayer("MaskedOverlay");
            this.cameraLayerMask = LayerMask.GetMask("MaskedOverlay");
        }

        public override void Enable()
        {
            RegisterSaveLoadListeners();
            partition = PopulatePartition<SaveLoadRoot>(new HashSet<Tag>(TargetIDs));

            Camera.main.cullingMask |= cameraLayerMask;
            SelectTool.Instance.SetLayerMask(cameraLayerMask);

            GridCompositor.Instance.ToggleMinor(false);
            base.Enable();
        }

        public override void Disable()
        {
            ResetDisplayValues(layerTargets.AsList());
            Camera.main.cullingMask &= ~cameraLayerMask;
            SelectTool.Instance.ClearLayerMask();

            UnregisterSaveLoadListeners();
            foreach (var icon in GameObject.FindObjectsByType<TubeOverlayIcon>(FindObjectsSortMode.None))
            {
                icon.SetVisible(false);
            }
            partition?.Clear();
            layerTargets.Clear();

            GridCompositor.Instance.ToggleMinor(false);
            base.Disable();
        }

        protected override void OnSaveLoadRootRegistered(SaveLoadRoot item)
        {
            if (TargetIDs.Contains(item.GetComponent<KPrefabID>().GetSaveLoadTag()))
                partition.Add(item);
        }

        protected override void OnSaveLoadRootUnregistered(SaveLoadRoot item)
        {
            if (item == null || item.gameObject == null)
                return;

            layerTargets.Remove(item);
            partition.Remove(item);
        }

        public override void Update()
        {
            Vector2I min, max;
            Grid.GetVisibleExtents(out min, out max);

            RemoveOffscreenTargets(layerTargets, min, max);

            partition.GetAllIntersecting(
                new Vector2(min.x, min.y), new Vector2(max.x, max.y), visibleRoots);
            foreach (SaveLoadRoot root in visibleRoots)
            {
                if (root == null) continue;

                AddTargetIfVisible(root, min, max, layerTargets, overlayLayer);

                var travelTube = root.GetComponent<TravelTube>();
                if (travelTube != null)
                {
                    bool isValidExitOnly = travelTube.GetIsValidExitOnly();
                    var icon = travelTube.GetComponent<TubeOverlayIcon>();
                    if (isValidExitOnly && icon == null)
                    {
                        icon = travelTube.FindOrAddComponent<TubeOverlayIcon>();
                        icon.SetupOutput();
                    }
                    icon?.SetVisible(isValidExitOnly);
                }

                var travelTubeBridge = root.GetComponent<TravelTubeBridge>();
                if (travelTube != null || travelTubeBridge != null)
                {
                    root.GetComponent<KBatchedAnimController>().TintColour = new Color32(0, 255, 255, 255);
                }

                var transitTubeAcess = root.GetComponent<TravelTubeEntrance>();
                if (transitTubeAcess != null)
                {
                    root.GetComponent<KBatchedAnimController>().TintColour = new Color32(0, 255, 255, 255);
                    var icon = transitTubeAcess.GetComponent<TubeOverlayIcon>();
                    if (icon == null)
                    {
                        icon = transitTubeAcess.FindOrAddComponent<TubeOverlayIcon>();
                        icon.SetupInput();
                    }
                    icon.SetVisible(true);
                }

            }
            visibleRoots.Clear();
        }

        public override HashedString ViewMode() => ID;
    }
}
