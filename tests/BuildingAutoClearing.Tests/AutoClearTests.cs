using BuildingAutoClearing;
using UnityEngine;

public sealed class AutoClearTests
{
    public AutoClearTests()
    {
        Grid.Solid = new bool[100];
        Grid.Foundation = new bool[100];
        Grid.WorldIdx = new byte[100];
        Grid.Element = Enumerable.Range(0, 100).Select(_ => new Element()).ToArray();
        Grid.Objects = new GameObject[100, 5];
        GameScenePartitioner.Instance = new GameScenePartitioner();
        GameScheduler.Instance = new GameScheduler();
        Game.Instance = new Game();
        Assets.DigPrefab = new GameObject();
    }

    [Fact]
    public void SpawnClearsOnlyExactOccupiedCellsInTheBuildingsWorldWithoutAButton()
    {
        AutoClear clearing = Create(11, new[] { 11, 13, 21, -1, 100 },
            new Extents { x = 1, y = 1, width = 3, height = 2 }, spawn: false);
        foreach (int cell in new[] { 1, 11, 12, 13, 21, 22, 31 })
            Grid.Solid[cell] = true;
        Grid.WorldIdx[21] = 1;
        Assert.Empty(Orders());
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);

        clearing.TestSpawn();
        clearing.Trigger(GameHashes.RefreshUserMenu);

        Assert.Empty(Game.Instance.userMenu.Buttons);
        Assert.Equal(new[] { 11, 13 }, Orders());
        Assert.All(Orders(), cell =>
        {
            GameObject order = Grid.Objects[cell, (int)ObjectLayer.DigPlacer];
            Assert.Equal(8, order.GetComponent<Prioritizable>().Priority.Value);
            Assert.Equal((int)Diggable.DiggableType.Tile, order.GetComponent<Diggable>().digTypeFlags);
        });
    }

    [Fact]
    public void TerrainChangesAreWatchedUntilDestroyedWithoutRemovingExistingOrders()
    {
        AutoClear clearing = Create(11, new[] { 11, 12 }, new Extents { x = 1, y = 1, width = 2, height = 1 });
        GameScenePartitioner.Instance.ChangeSolid(11);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Equal(new[] { 11 }, Orders());

        GameScenePartitioner.Instance.ChangeSolid(12);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Equal(new[] { 11, 12 }, Orders());
        clearing.TestCleanUp();
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
        GameScenePartitioner.Instance.ChangeSolid(11);
        Assert.Equal(0, GameScheduler.Instance.PendingCount);
    }

    [Fact]
    public void RotationReplacesTheWatcherAndUsesTheNewOccupiedCells()
    {
        AutoClear clearing = Create(11, new[] { 11, 12 }, new Extents { x = 1, y = 1, width = 2, height = 1 });
        GameScenePartitioner.Instance.ChangeSolid(12);
        Assert.Equal(1, GameScheduler.Instance.PendingCount);
        Building building = clearing.GetComponent<Building>();
        building.RotatedCells = new[] { 11, 21 };
        building.RotatedBounds = new Extents { x = 1, y = 1, width = 1, height = 2 };

        clearing.Trigger(GameHashes.Rotated);
        Assert.Equal(0, GameScheduler.Instance.PendingCount);
        Assert.Equal(0, GameScheduler.Instance.RetainedContextCount);
        GameScenePartitioner.Instance.ChangeSolid(12);
        GameScenePartitioner.Instance.ChangeSolid(21);
        GameScheduler.Instance.Advance(0.2f);

        Assert.Equal(1, GameScenePartitioner.Instance.WatcherCount);
        Assert.Equal(new[] { 21 }, Orders());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerrainBurstsProduceOneDelayedScanUsingTheLatestPriority(bool solar)
    {
        KMonoBehaviour clearing = solar ? CreateSolar() :
            Create(11, new[] { 11, 12, 13 }, new Extents { x = 1, y = 1, width = 3, height = 1 });
        int[] cells = solar ? new[] { 21, 22, 23 } : new[] { 11, 12, 13 };
        Prioritizable priority = clearing.GetComponent<Prioritizable>();
        if (solar)
            Toggle(clearing);
        Assert.Equal(1, priority.ReadCount);
        priority.Priority = new PrioritySetting { Value = 9 };
        foreach (int cell in cells)
            GameScenePartitioner.Instance.ChangeSolid(cell);
        GameScheduler.Instance.Advance(0.1f);
        foreach (int cell in cells)
            GameScenePartitioner.Instance.ChangeSolid(cell);
        Assert.Empty(Orders());
        Assert.Equal(1, GameScheduler.Instance.ScheduledCount);
        Assert.Equal(1, GameScheduler.Instance.PendingCount);

        GameScheduler.Instance.Advance(0.1f);

        Assert.Equal(cells, Orders());
        Assert.Equal(2, priority.ReadCount);
        Assert.Equal(0, GameScheduler.Instance.PendingCount);
        Assert.All(cells, cell => Assert.Equal(9,
            Grid.Objects[cell, (int)ObjectLayer.DigPlacer].GetComponent<Prioritizable>().Priority.Value));

        Grid.Objects[cells[0], (int)ObjectLayer.DigPlacer] = null;
        GameScenePartitioner.Instance.ChangeSolid(cells[0]);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Equal(cells, Orders());
        Assert.Equal(3, priority.ReadCount);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PendingTerrainScansAreCancelledWhenDisabledOrDestroyed(bool solar, bool destroy)
    {
        KMonoBehaviour clearing = solar ? CreateSolar() :
            Create(11, new[] { 11 }, new Extents { x = 1, y = 1, width = 1, height = 1 });
        if (solar)
            Toggle(clearing);
        GameScenePartitioner.Instance.ChangeSolid(solar ? 24 : 11);
        Assert.Equal(1, GameScheduler.Instance.PendingCount);

        if (destroy)
            clearing.TestCleanUp();
        else
            Toggle(clearing);

        Assert.Equal(0, GameScheduler.Instance.PendingCount);
        Assert.Equal(0, GameScheduler.Instance.RetainedContextCount);
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
        GameScheduler.Instance.Advance(1f);
        Assert.Empty(Orders());
    }

    [Fact]
    public void EveryBuildingStartsItsOwnWatcherOnSpawn()
    {
        Create(11, new[] { 11 }, new Extents { x = 1, y = 1, width = 1, height = 1 });
        AutoClear target = Create(22, new[] { 22 }, new Extents { x = 2, y = 2, width = 1, height = 1 }, spawn: false);
        Grid.Solid[22] = true;
        Assert.Equal(1, GameScenePartitioner.Instance.WatcherCount);

        target.TestSpawn();
        Assert.Equal(2, GameScenePartitioner.Instance.WatcherCount);
        Assert.Equal(new[] { 22 }, Orders());
    }

    [Fact]
    public void RocketLoadedInFlightStartsClearingAtItsLandingPad()
    {
        AutoClear clearing = Create(-1, new[] { 0, 0 },
            new Extents { x = -1, y = -1, width = 3, height = 2 }, spawn: false);
        RocketModule rocket = clearing.gameObject.AddComponent<RocketModule>();
        Grid.Solid[22] = true;

        clearing.TestSpawn();
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
        Assert.Empty(Orders());

        Building building = clearing.GetComponent<Building>();
        building.RotatedCells = new[] { 22, 23 };
        building.RotatedBounds = new Extents { x = 2, y = 2, width = 2, height = 1 };
        rocket.MoveToPad(22);
        Assert.Equal(new[] { 22 }, Orders());
        Assert.Equal(1, GameScenePartitioner.Instance.WatcherCount);
        GameScenePartitioner.Instance.ChangeSolid(23);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Equal(new[] { 22, 23 }, Orders());
        clearing.TestCleanUp();
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
    }

    [Fact]
    public void RocketLaunchCancelsOldWatcherAndLandingTracksTheNewFootprint()
    {
        AutoClear clearing = Create(11, new[] { 11 },
            new Extents { x = 1, y = 1, width = 1, height = 1 }, spawn: false);
        RocketModule rocket = clearing.gameObject.AddComponent<RocketModule>();
        clearing.TestSpawn();
        GameScenePartitioner.Instance.ChangeSolid(11);
        Assert.Equal(1, GameScheduler.Instance.PendingCount);

        rocket.MoveToSpace();
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
        Assert.Equal(0, GameScheduler.Instance.PendingCount);
        Assert.Equal(0, GameScheduler.Instance.RetainedContextCount);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Empty(Orders());

        Building building = clearing.GetComponent<Building>();
        building.RotatedCells = new[] { 33 };
        building.RotatedBounds = new Extents { x = 3, y = 3, width = 1, height = 1 };
        Grid.Solid[33] = true;
        rocket.MoveToPad(33);
        Assert.Equal(new[] { 33 }, Orders());
        Assert.Equal(1, GameScenePartitioner.Instance.WatcherCount);
        GameScenePartitioner.Instance.ChangeSolid(11);
        Assert.Equal(0, GameScheduler.Instance.PendingCount);
    }

    [Fact]
    public void OffGridNonRocketBuildingStillFailsExplicitly()
    {
        AutoClear clearing = Create(-1, new[] { 0 },
            new Extents { x = -1, y = -1, width = 3, height = 2 }, spawn: false);

        Assert.Throws<InvalidOperationException>(() => clearing.TestSpawn());
        Assert.Equal(0, GameScenePartitioner.Instance.WatcherCount);
    }

    [Fact]
    public void BuiltTilesConstructionIndestructibleTerrainAndExistingOrdersAreLeftAlone()
    {
        int[] cells = { 11, 12, 13, 14, 15, 16 };
        AutoClear clearing = Create(11, cells, new Extents { x = 1, y = 1, width = 6, height = 1 }, spawn: false);
        foreach (int cell in cells)
            Grid.Solid[cell] = true;
        Grid.Foundation[11] = true;
        var construction = new GameObject();
        construction.AddComponent<Constructable>();
        Grid.Objects[12, (int)ObjectLayer.Construction] = construction;
        Grid.Element[13].hardness = byte.MaxValue;
        var existingOrder = new GameObject();
        existingOrder.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = 2 };
        existingOrder.AddComponent<Diggable>().digTypeFlags = (int)Diggable.DiggableType.Tile;
        Grid.Objects[14, (int)ObjectLayer.DigPlacer] = existingOrder;
        Grid.Element[15].IsSolid = false;

        clearing.TestSpawn();

        Assert.Equal(new[] { 14, 16 }, Orders());
        Assert.Same(existingOrder, Grid.Objects[14, (int)ObjectLayer.DigPlacer]);
        Assert.Equal(2, existingOrder.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void BackwallOnlyOrderAlsoDigsBlockingTileWithoutChangingItsPriority()
    {
        AutoClear clearing = Create(11, new[] { 11 },
            new Extents { x = 1, y = 1, width = 1, height = 1 }, spawn: false);
        Grid.Solid[11] = true;
        var existingOrder = new GameObject();
        Diggable diggable = existingOrder.AddComponent<Diggable>();
        diggable.digTypeFlags = (int)Diggable.DiggableType.Backwall;
        existingOrder.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = 2 };
        Grid.Objects[11, (int)ObjectLayer.DigPlacer] = existingOrder;

        clearing.TestSpawn();
        Assert.Same(existingOrder, Grid.Objects[11, (int)ObjectLayer.DigPlacer]);
        Assert.Equal((int)(Diggable.DiggableType.Tile | Diggable.DiggableType.Backwall), diggable.digTypeFlags);
        Assert.Equal(1, diggable.ChoreResetCount);
        Assert.Equal(2, existingOrder.GetComponent<Prioritizable>().Priority.Value);

        GameScenePartitioner.Instance.ChangeSolid(11);
        GameScheduler.Instance.Advance(0.2f);
        Assert.Equal(1, diggable.ChoreResetCount);
    }

    [Fact]
    public void BackwallOnlyOrderOnConstructionIsNotChanged()
    {
        AutoClear clearing = Create(11, new[] { 11 },
            new Extents { x = 1, y = 1, width = 1, height = 1 }, spawn: false);
        Grid.Solid[11] = true;
        var existingOrder = new GameObject();
        Diggable diggable = existingOrder.AddComponent<Diggable>();
        diggable.digTypeFlags = (int)Diggable.DiggableType.Backwall;
        Grid.Objects[11, (int)ObjectLayer.DigPlacer] = existingOrder;
        var construction = new GameObject();
        construction.AddComponent<Constructable>();
        Grid.Objects[11, (int)ObjectLayer.Construction] = construction;

        clearing.TestSpawn();
        Assert.Equal((int)Diggable.DiggableType.Backwall, diggable.digTypeFlags);
        Assert.Equal(0, diggable.ChoreResetCount);
    }

    [Fact]
    public void SolarPanelLeavesAnyExistingDigOrderUnchanged()
    {
        SolarPanelAutoClearing.AutoDig solar = CreateSolar();
        Grid.Solid[21] = true;
        var existingOrder = new GameObject();
        Diggable diggable = existingOrder.AddComponent<Diggable>();
        diggable.digTypeFlags = (int)Diggable.DiggableType.Backwall;
        existingOrder.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = 2 };
        Grid.Objects[21, (int)ObjectLayer.DigPlacer] = existingOrder;

        Toggle(solar);

        Assert.Same(existingOrder, Grid.Objects[21, (int)ObjectLayer.DigPlacer]);
        Assert.Equal((int)Diggable.DiggableType.Backwall, diggable.digTypeFlags);
        Assert.Equal(2, existingOrder.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void BuildingWithoutOtherPriorityUsersCanSetDigOrderPriority()
    {
        AutoClear clearing = Create(11, new[] { 11 },
            new Extents { x = 1, y = 1, width = 1, height = 1 }, spawn: false);
        Prioritizable priority = clearing.GetComponent<Prioritizable>();
        Assert.True(priority.IsPrioritizable());
        priority.SetMasterPriority(new PrioritySetting { Value = 9 });
        Grid.Solid[11] = true;

        clearing.TestSpawn();
        Assert.Equal(9, Grid.Objects[11, (int)ObjectLayer.DigPlacer]
            .GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void MissingDigPrefabFailsExplicitly()
    {
        AutoClear clearing = Create(11, new[] { 11 }, new Extents { x = 1, y = 1, width = 1, height = 1 }, spawn: false);
        Grid.Solid[11] = true;
        Assets.DigPrefab = null;

        Assert.Throws<InvalidOperationException>(() => clearing.TestSpawn());
    }

    [Theory]
    [InlineData(true, false, ObjectLayer.Building)]
    [InlineData(false, true, ObjectLayer.Building)]
    [InlineData(false, false, ObjectLayer.Backwall)]
    public void TileBuildingsDoNotGetFootprintClearing(bool foundation, bool tilePiece, ObjectLayer layer)
    {
        Assert.False(AutoClear.Supports(new BuildingDef
        {
            IsFoundation = foundation,
            IsTilePiece = tilePiece,
            ObjectLayer = layer
        }));
        Assert.True(AutoClear.Supports(new BuildingDef { ObjectLayer = ObjectLayer.Building }));
    }

    private static AutoClear Create(int origin, int[] cells, Extents bounds, bool spawn = true)
    {
        var go = new GameObject();
        go.transform.SetPosition(new Vector3 { Cell = origin });
        Building building = go.AddComponent<Building>();
        building.PlacementCells = cells;
        building.Bounds = bounds;
        go.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = 8 };
        AutoClear clearing = go.AddComponent<AutoClear>();
        clearing.TestPrefabInit();
        if (spawn)
            clearing.TestSpawn();
        return clearing;
    }

    private static SolarPanelAutoClearing.AutoDig CreateSolar()
    {
        var go = new GameObject();
        go.transform.SetPosition(new Vector3 { Cell = 14 });
        go.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = 8 };
        go.AddComponent<KSelectable>();
        var clearing = go.AddComponent<SolarPanelAutoClearing.AutoDig>();
        clearing.TestPrefabInit();
        clearing.TestSpawn();
        return clearing;
    }

    private static void Toggle(KMonoBehaviour clearing)
    {
        Game.Instance.userMenu.Buttons.Clear();
        clearing.Trigger(GameHashes.RefreshUserMenu);
        Assert.Single(Game.Instance.userMenu.Buttons).OnClick();
    }

    private static int[] Orders()
    {
        return Enumerable.Range(0, 100)
            .Where(cell => Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null).ToArray();
    }
}
