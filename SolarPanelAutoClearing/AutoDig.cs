using System;
using KSerialization;
using UnityEngine;

namespace SolarPanelAutoClearing
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class AutoDig : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private bool enabledForPanel;

        private readonly bool[] solid = new bool[21];
        private static StatusItem automationStatus;
        private KSelectable selectable;
        private Guid statusHandle;
        private int origin;
        private int world;
        private Prioritizable priority;
        private HandleVector<int>.Handle terrainChanges;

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
            UpdateCells(false);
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
            if (terrainChanges.IsValid() && GameScenePartitioner.Instance != null)
                GameScenePartitioner.Instance.Free(ref terrainChanges);
        }

        private static void OnTerrainChanged(object context, object data)
        {
            ((AutoDig)context).UpdateCells(true);
        }

        private void UpdateCells(bool markNewTiles)
        {
            for (int y = 1; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    int index = (y - 1) * 7 + x + 3;
                    if (!Grid.IsCellOffsetValid(origin, x, y))
                    {
                        solid[index] = false;
                        continue;
                    }

                    int cell = Grid.OffsetCell(origin, x, y);
                    bool isSolid = Grid.IsValidCellInWorld(cell, world) && Grid.Solid[cell];
                    if (markNewTiles && isSolid && !solid[index])
                        MarkForDig(cell);
                    solid[index] = isSolid;
                }
            }
        }

        private void MarkForDig(int cell)
        {
            if (Grid.Foundation[cell] || !Grid.Element[cell].IsSolid ||
                Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null)
                return;

            for (int layer = 0; layer < Grid.ObjectLayers.Length; layer++)
            {
                GameObject obj = Grid.Objects[cell, layer];
                if (obj != null && obj.GetComponent<Constructable>() != null)
                    return;
            }

            GameObject prefab = Assets.GetPrefab(new Tag("DigPlacer"));
            if (prefab == null)
                throw new InvalidOperationException("[SolarPanelAutoClearing] Dig placer prefab is missing.");

            GameObject marker = Util.KInstantiate(prefab);
            marker.GetComponent<Diggable>().digTypeFlags = (int)Diggable.DiggableType.Tile;
            Vector3 position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Move);
            position.z -= 0.15f;
            marker.transform.SetPosition(position);
            Grid.Objects[cell, (int)ObjectLayer.DigPlacer] = marker;
            marker.SetActive(true);
            marker.GetComponent<Prioritizable>().SetMasterPriority(priority.GetMasterPriority());
        }
    }
}
