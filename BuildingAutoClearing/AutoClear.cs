using System;
using HarmonyLib;
using KSerialization;
using OniModCommon;

namespace BuildingAutoClearing
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoClear : KMonoBehaviour, ISaveLoadable
    {
        private Building building;
        private Prioritizable priority;
        private HandleVector<int>.Handle terrainChanges;
        private SchedulerHandle pendingScan;

        internal static bool Supports(BuildingDef definition)
        {
            return definition != null && !definition.IsFoundation && !definition.IsTilePiece &&
                definition.ObjectLayer != ObjectLayer.Backwall;
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Prioritizable.AddRef(gameObject);
            Subscribe((int)GameHashes.Rotated, OnRotated);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            building = GetComponent<Building>();
            priority = GetComponent<Prioritizable>();
            if (building == null || priority == null)
                throw new InvalidOperationException("[BuildingAutoClearing] Building or priority component is missing.");
            StartWatching();
        }

        protected override void OnCleanUp()
        {
            StopWatching();
            base.OnCleanUp();
        }

        private void OnRotated(object data)
        {
            if (!isSpawned)
                return;
            StopWatching();
            building.RefreshCells();
            StartWatching();
        }

        private void StartWatching()
        {
            if (!Grid.IsValidCell(Grid.PosToCell(building)))
            {
                if (GetComponent<RocketModule>() != null)
                    return;
                throw new InvalidOperationException("[BuildingAutoClearing] Building position is outside the game grid.");
            }

            Extents bounds = building.GetExtents();
            int left = Math.Max(0, bounds.x);
            int bottom = Math.Max(0, bounds.y);
            int right = Math.Min(Grid.WidthInCells, bounds.x + bounds.width);
            int top = Math.Min(Grid.HeightInCells, bounds.y + bounds.height);
            if (left >= right || bottom >= top)
                throw new InvalidOperationException("[BuildingAutoClearing] Building footprint is outside the game grid.");

            terrainChanges = GameScenePartitioner.Instance.Add("Building Auto Clearing", gameObject,
                left, bottom, right - left, top - bottom,
                GameScenePartitioner.Instance.solidChangedLayer, OnTerrainChanged, this);
            MarkFootprintForDig();
        }

        internal void OnRocketMoved()
        {
            if (!isSpawned)
                return;
            StopWatching();
            StartWatching();
        }

        private void StopWatching()
        {
            NaturalTileDigging.CancelScan(ref pendingScan);
            if (terrainChanges.IsValid() && GameScenePartitioner.Instance != null)
                GameScenePartitioner.Instance.Free(ref terrainChanges);
            terrainChanges = default;
        }

        private static void OnTerrainChanged(object context, object data)
        {
            AutoClear clearing = (AutoClear)context;
            NaturalTileDigging.QueueScan(ref clearing.pendingScan, "Building Auto Clearing", RunScheduledScan, clearing);
        }

        private static void RunScheduledScan(object context)
        {
            AutoClear clearing = (AutoClear)context;
            clearing.pendingScan = default;
            if (clearing != null && clearing.isSpawned)
                clearing.MarkFootprintForDig();
        }

        private void MarkFootprintForDig()
        {
            int origin = Grid.PosToCell(building);
            if (!Grid.IsValidCell(origin))
                throw new InvalidOperationException("[BuildingAutoClearing] Building position is outside the game grid.");
            int world = Grid.WorldIdx[origin];
            PrioritySetting scanPriority = priority.GetMasterPriority();
            foreach (int cell in building.PlacementCells)
            {
                if (Grid.IsValidCellInWorld(cell, world))
                    NaturalTileDigging.MarkForDig(cell, scanPriority, "BuildingAutoClearing");
            }
        }

    }

    [HarmonyPatch(typeof(RocketModule), nameof(RocketModule.MoveToSpace))]
    internal static class RocketMoveToSpacePatch
    {
        internal static void Postfix(RocketModule __instance)
        {
            __instance.GetComponent<AutoClear>()?.OnRocketMoved();
        }
    }

    [HarmonyPatch(typeof(RocketModule), nameof(RocketModule.MoveToPad))]
    internal static class RocketMoveToPadPatch
    {
        internal static void Postfix(RocketModule __instance)
        {
            __instance.GetComponent<AutoClear>()?.OnRocketMoved();
        }
    }
}
