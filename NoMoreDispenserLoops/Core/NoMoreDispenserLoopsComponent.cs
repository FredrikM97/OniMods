using System;
using KSerialization;
using UnityEngine;
using HarmonyLib;

[SerializationConfig(MemberSerialization.OptIn)]
public sealed class NoMoreDispenserLoopsComponent : KMonoBehaviour, ISaveLoadable
{
    private const int RefreshUserMenuHash = 493375141;

    private enum PickupMode
    {
        PickupAllowed,
        PickupPrevented,
        PickupPreventedExceptForHigherPriority
    }

    [Serialize]
    private bool excludeDropTile = false;

    [Serialize]
    private bool allowHigherPriority = false;

    [Serialize]
    private bool debrisOnly = false;

    private int registeredCell = Grid.InvalidCell;
    private int dropCell = Grid.InvalidCell;
    private int watchedBottomCell = Grid.InvalidCell;
    private int storageId;
    private bool spawned;
    private Prioritizable prioritizable;
    private TreeFilterable filterable;
    private HandleVector<int>.Handle terrainChanges;
    private static readonly Action<object, object> TerrainChanged = OnTerrainChanged;
    private static readonly Action<object, object> RefreshUserMenuDelegate = OnRefreshUserMenu;

    private PickupMode CurrentPickupMode
    {
        get
        {
            if (!excludeDropTile)
                return PickupMode.PickupAllowed;
            return allowHigherPriority
                ? PickupMode.PickupPreventedExceptForHigherPriority
                : PickupMode.PickupPrevented;
        }
    }

    internal bool AllowHigherPriority { get { return allowHigherPriority; } }
    internal bool DebrisOnly { get { return debrisOnly; } }
    internal int StorageId { get { return storageId; } }
    internal PrioritySetting Priority { get { return prioritizable.GetMasterPriority(); } }
    internal int RegisteredCell { get { return registeredCell; } }

    internal bool FilterContainsPrefabTag(Tag prefabTag)
    {
        return filterable.ContainsTag(prefabTag);
    }

    public bool GetCheckboxValue()
    {
        return excludeDropTile;
    }

    public void SetCheckboxValue(bool value)
    {
        if (excludeDropTile == value)
            return;

        UnregisterCell();
        excludeDropTile = value;
        RegisterCell();
        DropTileHighlight.Refresh(this);
    }

    internal void SetAllowHigherPriority(bool value)
    {
        if (allowHigherPriority == value)
            return;
        if (registeredCell != Grid.InvalidCell)
            DropTileRegistry.PriorityExceptionChanged(value);
        allowHigherPriority = value;
    }

    internal void SetDebrisOnly(bool value)
    {
        debrisOnly = value;
    }

    protected override void OnPrefabInit()
    {
        base.OnPrefabInit();
        Subscribe((int)GameHashes.Rotated, OnRotated);
        Subscribe(RefreshUserMenuHash, RefreshUserMenuDelegate, this);
    }

    protected override void OnSpawn()
    {
        base.OnSpawn();
        DropTileRegistry.EnsureInitialized(Grid.CellCount);
        Storage storage = GetComponent<Storage>();
        if (storage == null)
            throw new System.InvalidOperationException("No More Dispenser Loops: dispenser storage is missing.");
        prioritizable = GetComponent<Prioritizable>();
        if (prioritizable == null)
            throw new System.InvalidOperationException("No More Dispenser Loops: dispenser priority is missing.");
        filterable = GetComponent<TreeFilterable>();
        if (filterable == null)
            throw new System.InvalidOperationException("No More Dispenser Loops: dispenser filter is missing.");
        storageId = storage.GetInstanceID();
        DropTileRegistry.RegisterDispenser(storageId, this);
        spawned = true;
        RegisterCell();
    }

    protected override void OnCleanUp()
    {
        UnregisterCell();
        DropTileRegistry.UnregisterDispenser(storageId);
        spawned = false;
        DropTileHighlight.Clear(this);
        base.OnCleanUp();
    }

    private void OnRotated(object data)
    {
        UnregisterCell();
        RegisterCell();
        DropTileHighlight.Refresh(this);
    }

    private static void OnRefreshUserMenu(object context, object data)
    {
        var component = (NoMoreDispenserLoopsComponent)context;
        component.AddPickupModeButton();
        component.AddRefillSourceButton();
    }

    private void AddRefillSourceButton()
    {
        string label;
        string tooltip;
        if (debrisOnly)
        {
            label = "Allow Stored Items";
            tooltip = "This dispenser refills only from loose items on the ground.\nChoose this to also allow items from lower-priority storage.";
        }
        else
        {
            label = "Debris Only";
            tooltip = "This dispenser refills from loose items and from lower-priority storage.\nChoose this to refill only from loose items on the ground.";
        }

        Game.Instance.userMenu.AddButton(gameObject,
            new KIconButtonMenu.ButtonInfo(iconName: "action_empty_contents", text: label,
                on_click: () => SetDebrisOnly(!debrisOnly), tooltipText: tooltip));
    }

    private void AddPickupModeButton()
    {
        string label;
        string tooltip;
        switch (CurrentPickupMode)
        {
            case PickupMode.PickupPrevented:
                label = "Allow Higher";
                tooltip = "Matching items on this drop tile cannot be picked up to refill any Automatic Dispenser.\nChoose this to allow pickup only for strictly higher-priority dispensers.";
                break;
            case PickupMode.PickupPreventedExceptForHigherPriority:
                label = "Allow All Pickup";
                tooltip = "Matching items are blocked from all dispensers except those with a strictly higher building priority.\nChoose this to allow pickup by all Automatic Dispensers.";
                break;
            default:
                label = "Prevent Pickup";
                tooltip = "Matching items on this drop tile can be picked up by any Automatic Dispenser.\nChoose this to prevent pickup from this tile.";
                break;
        }

        Game.Instance.userMenu.AddButton(gameObject,
            new KIconButtonMenu.ButtonInfo(iconName: "action_building_disabled", text: label,
                on_click: CyclePickupMode, tooltipText: tooltip));
    }

    private void CyclePickupMode()
    {
        switch (CurrentPickupMode)
        {
            case PickupMode.PickupAllowed:
                SetAllowHigherPriority(false);
                SetCheckboxValue(true);
                break;
            case PickupMode.PickupPrevented:
                SetAllowHigherPriority(true);
                break;
            case PickupMode.PickupPreventedExceptForHigherPriority:
                SetCheckboxValue(false);
                SetAllowHigherPriority(false);
                break;
        }
    }

    private static void OnTerrainChanged(object context, object data)
    {
        var component = (NoMoreDispenserLoopsComponent)context;
        int previousCell = component.registeredCell;
        component.UpdateLandingCell();
        if (component.registeredCell != previousCell)
            DropTileHighlight.Refresh(component);
    }

    private void RegisterCell()
    {
        if (!excludeDropTile || !spawned)
            return;

        ObjectDispenser dispenser = GetComponent<ObjectDispenser>();
        if (dispenser == null)
            return;

        Rotatable rotatable = GetComponent<Rotatable>();
        CellOffset offset = rotatable == null
            ? dispenser.dropOffset
            : rotatable.GetRotatedCellOffset(dispenser.dropOffset);
        dropCell = Grid.OffsetCell(Grid.PosToCell(gameObject), offset);
        if (!Grid.IsValidCell(dropCell) || Grid.WorldIdx[dropCell] == byte.MaxValue)
        {
            dropCell = Grid.InvalidCell;
            return;
        }

        UpdateLandingCell();
    }

    private void UpdateLandingCell()
    {
        // Solid-change notifications can also be raised without a change in solidity.
        if (registeredCell == dropCell &&
            ((watchedBottomCell == dropCell && Grid.IsSolidCell(dropCell)) ||
             (watchedBottomCell == Grid.CellBelow(dropCell) &&
              !Grid.IsSolidCell(dropCell) && Grid.IsSolidCell(watchedBottomCell))))
            return;

        int bottomCell;
        int landingCell = FindLandingCell(dropCell, out bottomCell);

        if (watchedBottomCell != bottomCell)
        {
            if (terrainChanges.IsValid())
                GameScenePartitioner.Instance.Free(ref terrainChanges);
            Grid.CellToXY(dropCell, out int x, out int topY);
            Grid.CellToXY(bottomCell, out _, out int bottomY);
            terrainChanges = GameScenePartitioner.Instance.Add("No More Dispenser Loops", gameObject,
                x, bottomY, 1, topY - bottomY + 1, GameScenePartitioner.Instance.solidChangedLayer,
                TerrainChanged, this);
            watchedBottomCell = bottomCell;
        }

        if (registeredCell != landingCell)
        {
            if (registeredCell != Grid.InvalidCell)
                DropTileRegistry.RemoveCell(registeredCell, this);
            registeredCell = landingCell;
            if (landingCell != Grid.InvalidCell)
                DropTileRegistry.AddCell(landingCell, this);
        }
    }

    internal static int FindLandingCell(int dropCell, out int bottomCell)
    {
        bottomCell = dropCell;
        int landingCell = Grid.InvalidCell;
        if (!Grid.IsValidCell(dropCell) || Grid.WorldIdx[dropCell] == byte.MaxValue)
            return landingCell;
        if (Grid.IsSolidCell(dropCell))
            landingCell = dropCell;
        else
        {
            int current = dropCell;
            while (true)
            {
                int below = Grid.CellBelow(current);
                if (!Grid.IsValidCell(below) || Grid.WorldIdx[below] != Grid.WorldIdx[dropCell])
                {
                    bottomCell = current;
                    break;
                }
                bottomCell = below;
                if (Grid.IsSolidCell(below))
                {
                    landingCell = current;
                    break;
                }
                current = below;
            }
        }

        return landingCell;
    }

    private void UnregisterCell()
    {
        if (terrainChanges.IsValid() && GameScenePartitioner.Instance != null)
            GameScenePartitioner.Instance.Free(ref terrainChanges);
        dropCell = Grid.InvalidCell;
        watchedBottomCell = Grid.InvalidCell;
        if (registeredCell != Grid.InvalidCell)
        {
            DropTileRegistry.RemoveCell(registeredCell, this);
            registeredCell = Grid.InvalidCell;
        }
    }
}

[HarmonyPatch(typeof(ObjectDispenserConfig), "DoPostConfigureComplete")]
internal static class DispenserComponentRegistrationPatch
{
    private static void Postfix(GameObject go)
    {
        go.AddOrGet<NoMoreDispenserLoopsComponent>();
    }
}
