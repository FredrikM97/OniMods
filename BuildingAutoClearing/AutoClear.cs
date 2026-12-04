using System;
using KSerialization;
using OniModCommon;

namespace BuildingAutoClearing
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoClear : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private bool enabledForBuilding;

        private static StatusItem automationStatus;
        private Building building;
        private Prioritizable priority;
        private KSelectable selectable;
        private Guid statusHandle;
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
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.Rotated, OnRotated);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            building = GetComponent<Building>();
            priority = GetComponent<Prioritizable>();
            selectable = GetComponent<KSelectable>();
            if (building == null || priority == null || selectable == null)
                throw new InvalidOperationException("[BuildingAutoClearing] Building, priority, or selection component is missing.");

            if (automationStatus == null)
            {
                automationStatus = new StatusItem("BuildingAutoClearing", ModStrings.STATUS.NAME,
                    ModStrings.STATUS.TOOLTIP, "", StatusItem.IconType.Info,
                    NotificationType.Neutral, false, OverlayModes.None.ID, showWorldIcon: false,
                    resolve_string_callback: ResolveStatus);
                automationStatus.resolveTooltipCallback = ResolveStatus;
            }

            if (enabledForBuilding)
                StartWatching();
            RefreshStatus();
        }

        protected override void OnCleanUp()
        {
            StopWatching();
            if (selectable != null && statusHandle != Guid.Empty)
                statusHandle = selectable.RemoveStatusItem(statusHandle);
            base.OnCleanUp();
        }

        private static string ResolveStatus(string text, object data)
        {
            return text.Replace("{State}", ((AutoClear)data).enabledForBuilding
                ? ModStrings.STATUS.ENABLED : ModStrings.STATUS.DISABLED);
        }

        private void RefreshStatus()
        {
            statusHandle = selectable.ReplaceStatusItem(statusHandle, automationStatus, this);
        }

        private void OnRefreshUserMenu(object data)
        {
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
                iconName: "action_building_disabled",
                text: enabledForBuilding ? ModStrings.MENU.DISABLE : ModStrings.MENU.ENABLE,
                on_click: Toggle,
                tooltipText: enabledForBuilding
                    ? ModStrings.MENU.DISABLE_TOOLTIP : ModStrings.MENU.ENABLE_TOOLTIP));
        }

        private void Toggle()
        {
            SetEnabled(!enabledForBuilding);
        }

        private void OnCopySettings(object data)
        {
            UnityEngine.GameObject sourceObject = data as UnityEngine.GameObject;
            AutoClear source = sourceObject == null ? null : sourceObject.GetComponent<AutoClear>();
            if (source != null)
                SetEnabled(source.enabledForBuilding);
        }

        private void SetEnabled(bool value)
        {
            if (enabledForBuilding == value)
                return;
            enabledForBuilding = value;
            if (!isSpawned)
                return;
            if (enabledForBuilding)
                StartWatching();
            else
                StopWatching();
            RefreshStatus();
        }

        private void OnRotated(object data)
        {
            if (!isSpawned)
                return;
            StopWatching();
            building.RefreshCells();
            if (enabledForBuilding)
                StartWatching();
        }

        private void StartWatching()
        {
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
            if (clearing.enabledForBuilding)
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
            if (!enabledForBuilding)
                return;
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
}
