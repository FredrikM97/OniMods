using System;
using KSerialization;
using OniModCommon;
using UnityEngine;

namespace SolarPanelAutoClearing
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoDig : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private bool enabledForPanel;

        private static StatusItem automationStatus;
        private KSelectable selectable;
        private Guid statusHandle;
        private int origin;
        private int world;
        private Prioritizable priority;
        private HandleVector<int>.Handle terrainChanges;
        private SchedulerHandle pendingScan;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            origin = Grid.PosToCell(gameObject);
            world = Grid.WorldIdx[origin];
            priority = GetComponent<Prioritizable>();
            if (priority == null)
                throw new InvalidOperationException("[SolarPanelAutoClearing] Solar panel priority is missing.");
            selectable = GetComponent<KSelectable>();
            if (selectable == null)
                throw new InvalidOperationException("[SolarPanelAutoClearing] Solar panel selection component is missing.");

            if (automationStatus == null)
            {
                automationStatus = new StatusItem("SolarPanelAutoClearing", ModStrings.STATUS.NAME,
                    ModStrings.STATUS.TOOLTIP, "", StatusItem.IconType.Info,
                    NotificationType.Neutral, false, OverlayModes.None.ID, showWorldIcon: false,
                    resolve_string_callback: ResolveStatus);
                automationStatus.resolveTooltipCallback = ResolveStatus;
            }

            if (enabledForPanel)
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
            AutoDig panel = (AutoDig)data;
            return text.Replace("{State}", panel.enabledForPanel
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
                text: enabledForPanel ? ModStrings.MENU.DISABLE : ModStrings.MENU.ENABLE,
                on_click: Toggle,
                tooltipText: enabledForPanel
                    ? ModStrings.MENU.DISABLE_TOOLTIP
                    : ModStrings.MENU.ENABLE_TOOLTIP));
        }

        private void Toggle()
        {
            SetEnabled(!enabledForPanel);
        }

        private void OnCopySettings(object data)
        {
            AutoDig source = ((GameObject)data).GetComponent<AutoDig>();
            if (source != null)
                SetEnabled(source.enabledForPanel);
        }

        private void SetEnabled(bool value)
        {
            if (enabledForPanel == value)
                return;

            enabledForPanel = value;
            if (!isSpawned)
                return;

            if (enabledForPanel)
                StartWatching();
            else
                StopWatching();
            RefreshStatus();
        }

        private void StartWatching()
        {
            MarkAreaForDig();
            Grid.CellToXY(origin, out int x, out int y);
            int left = Math.Max(0, x - 3);
            int right = Math.Min(Grid.WidthInCells - 1, x + 3);
            int bottom = y + 1;
            int top = Math.Min(Grid.HeightInCells - 1, y + 3);
            if (bottom <= top)
                terrainChanges = GameScenePartitioner.Instance.Add("Solar Panel Auto Clearing", gameObject,
                    left, bottom, right - left + 1, top - bottom + 1,
                    GameScenePartitioner.Instance.solidChangedLayer, OnTerrainChanged, this);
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
            AutoDig panel = (AutoDig)context;
            if (panel.enabledForPanel)
                NaturalTileDigging.QueueScan(ref panel.pendingScan, "Solar Panel Auto Clearing", RunScheduledScan, panel);
        }

        private static void RunScheduledScan(object context)
        {
            AutoDig panel = (AutoDig)context;
            panel.pendingScan = default;
            if (panel != null && panel.isSpawned)
                panel.MarkAreaForDig();
        }

        private void MarkAreaForDig()
        {
            if (!enabledForPanel)
                return;
            PrioritySetting scanPriority = priority.GetMasterPriority();
            for (int y = 1; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    if (!Grid.IsCellOffsetValid(origin, x, y))
                        continue;

                    int cell = Grid.OffsetCell(origin, x, y);
                    if (Grid.IsValidCellInWorld(cell, world) && Grid.Solid[cell])
                        NaturalTileDigging.MarkForDig(cell, scanPriority, "SolarPanelAutoClearing");
                }
            }
        }
    }
}
