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
        // Update runs every frame, so look up each tube's components once.
        private readonly Dictionary<SaveLoadRoot, TubeParts> tubeParts = new Dictionary<SaveLoadRoot, TubeParts>();
        private static readonly Color32 TubeTint = new Color32(0, 255, 255, 255);

        private sealed class TubeParts
        {
            internal TravelTube Tube;
            internal bool Entrance;
            internal KBatchedAnimController Anim;
            internal TubeOverlayIcon Icon;
            internal int IconVisible = -1;

            internal void ShowIcon(bool visible)
            {
                int state = visible ? 1 : 0;
                if (Icon == null || IconVisible == state)
                    return;
                Icon.SetVisible(visible);
                IconVisible = state;
            }
        }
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
            // Every icon shown while enabled is tracked here, so no scene-wide search is needed.
            foreach (TubeParts parts in tubeParts.Values)
                parts.ShowIcon(false);
            partition?.Clear();
            layerTargets.Clear();
            tubeParts.Clear();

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
            if ((object)item != null)
                tubeParts.Remove(item);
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

                if (!tubeParts.TryGetValue(root, out TubeParts parts))
                {
                    parts = CreateParts(root);
                    tubeParts.Add(root, parts);
                }
                if (parts.Anim != null)
                    parts.Anim.TintColour = TubeTint;

                if (parts.Tube != null)
                {
                    bool isValidExitOnly = parts.Tube.GetIsValidExitOnly();
                    if (isValidExitOnly && parts.Icon == null)
                    {
                        parts.Icon = parts.Tube.FindOrAddComponent<TubeOverlayIcon>();
                        parts.Icon.SetupOutput();
                        parts.IconVisible = -1;
                    }
                    parts.ShowIcon(isValidExitOnly);
                }

                if (parts.Entrance)
                {
                    if (parts.Icon == null)
                    {
                        parts.Icon = root.FindOrAddComponent<TubeOverlayIcon>();
                        parts.Icon.SetupInput();
                        parts.IconVisible = -1;
                    }
                    parts.ShowIcon(true);
                }
            }
            visibleRoots.Clear();
        }

        private static TubeParts CreateParts(SaveLoadRoot root)
        {
            var parts = new TubeParts
            {
                Tube = root.GetComponent<TravelTube>(),
                Entrance = root.GetComponent<TravelTubeEntrance>() != null,
                Icon = root.GetComponent<TubeOverlayIcon>()
            };
            if (parts.Tube != null || parts.Entrance || root.GetComponent<TravelTubeBridge>() != null)
                parts.Anim = root.GetComponent<KBatchedAnimController>();
            return parts;
        }

        public override HashedString ViewMode() => ID;
    }
}
