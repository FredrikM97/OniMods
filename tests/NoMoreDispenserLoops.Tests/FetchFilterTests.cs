public sealed class FetchFilterTests : RegistryTest
{
    [Fact]
    public void PickupPolicyLeavesNonDispenserDestinationsUnchanged()
    {
        var scenario = new FetchScenario();
        var stored = new Pickupable { storage = new Storage { masterPriority = new PrioritySetting { Value = 9 } } };

        Assert.True(DispenserFetchFilter.IsExcluded(scenario.DropPile, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, scenario.Bin));
        Assert.True(DispenserFetchFilter.IsExcluded(stored, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(stored, scenario.Bin));
    }

    [Fact]
    public void ExcludedCellsDoNotBlockPickupForNormalStorageOrBuilding()
    {
        var scenario = new FetchScenario();
        var normalStorage = new Storage { Id = 3 };
        var buildingStorage = new Storage { Id = 4 };

        // Items on excluded cells should never be blocked when going to non-dispenser storage
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, normalStorage));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, buildingStorage));

        // Items already in lower-priority storage should also be freely pickable for non-dispenser destinations
        var fromStorage = new Pickupable { storage = scenario.Bin };
        Assert.False(DispenserFetchFilter.IsExcluded(fromStorage, normalStorage));
        Assert.False(DispenserFetchFilter.IsExcluded(fromStorage, buildingStorage));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ConveyorLoaderPickupIsNotFiltered(int priority)
    {
        var scenario = new FetchScenario();
        var loaderObject = new UnityEngine.GameObject();
        var loader = new Storage
        {
            Id = 3,
            gameObject = loaderObject,
            masterPriority = new PrioritySetting { Value = priority }
        };
        loaderObject.Storage = loader;
        loaderObject.Components[typeof(SolidConduitInbox)] = new SolidConduitInbox();
        var loaderChore = new FetchChore { destination = loader };
        var context = new Chore.Precondition.Context { chore = loaderChore, data = scenario.DropPile };
        var contexts = new List<Chore.Precondition.Context> { new() { chore = loaderChore } };
        Pickupable result = null;

        Assert.False(DispenserFetchFilter.IsExcluded(scenario.DropPile, loader));
        Assert.True(DispenserFindFetchTargetPatch.Prefix(loaderChore, Duplicant(), ref result));
        DispenserFetchPreconditionPatch.Prefix(ref context);
        Assert.Same(scenario.DropPile, context.data);
        Assert.False(DispenserFetchFilter.FilterDeliveries(loaderChore, scenario.DropPile, contexts));
        Assert.Single(contexts);
    }

    [Fact]
    public void DropTileProtectionDoesNotBlockLowerPriorityStorage()
    {
        var scenario = new FetchScenario();
        scenario.Bin.masterPriority = new PrioritySetting { Value = 4 };
        var stored = new Pickupable { cachedCell = 10, storage = scenario.Bin };

        Assert.True(DispenserFetchFilter.IsExcluded(scenario.DropPile, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.Alternate, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(stored, scenario.Dispenser));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public void StoragePriorityIsCheckedWithoutProtectedDropTiles(int sourcePriority, bool blocked)
    {
        var scenario = new FetchScenario();
        DropTileRegistry.RemoveCell(10);
        scenario.Bin.masterPriority = new PrioritySetting { Value = sourcePriority };
        var stored = new Pickupable { cachedCell = 12, storage = scenario.Bin };
        var context = new Chore.Precondition.Context
        {
            chore = scenario.Chore,
            consumerState = Robot(),
            data = stored
        };
        bool result = true;

        Assert.False(DropTileRegistry.HasExcludedCells);
        Assert.Equal(!blocked, DispenserFetchablePickupPatch.Prefix(
            stored, scenario.Chore, scenario.Dispenser, ref result));
        Assert.Equal(!blocked, result);
        DispenserFetchPreconditionPatch.Prefix(ref context);
        Assert.Same(blocked ? null : stored, context.data);

        result = true;
        Assert.True(DispenserFetchablePickupPatch.Prefix(
            stored, scenario.Chore, scenario.Bin, ref result));
        Assert.True(result);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public void TargetSelectionSkipsEqualOrHigherPriorityStorage(int sourcePriority, bool blocked)
    {
        var scenario = new FetchScenario();
        scenario.Bin.masterPriority = new PrioritySetting { Value = sourcePriority };
        var stored = new Pickupable { cachedCell = 12, storage = scenario.Bin };
        scenario.Manager.pickups.Insert(0, FetchScenario.Candidate(stored, 0));

        Assert.Same(blocked ? scenario.Alternate : stored, scenario.FindTarget());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void DebrisOnlyBlocksStorageAtAnyPriority(int sourcePriority)
    {
        var scenario = new FetchScenario();
        scenario.Component.SetDebrisOnly(true);
        scenario.Bin.masterPriority = new PrioritySetting { Value = sourcePriority };
        var stored = new Pickupable { cachedCell = 12, storage = scenario.Bin };

        Assert.True(DispenserFetchFilter.IsExcluded(stored, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(scenario.Alternate, scenario.Dispenser));
        Assert.False(DispenserFetchFilter.IsExcluded(stored, new Storage { Id = 3 }));
    }

    [Fact]
    public void DebrisOnlyFindsLooseItemBehindNearerStoredItem()
    {
        var scenario = new FetchScenario();
        DropTileRegistry.RemoveCell(10);
        scenario.Bin.masterPriority = new PrioritySetting { Value = 4 };
        var stored = new Pickupable { cachedCell = 12, storage = scenario.Bin };
        var storedCandidate = FetchScenario.Candidate(stored, 0);
        scenario.Group.finalPickups[0] = storedCandidate;
        scenario.Group.eligible.Add(storedCandidate);
        scenario.Group.costs.Add(12, 0);
        scenario.Manager.pickups[0] = storedCandidate;
        Game.Instance.fetchManager = scenario.Manager;
        Pickupable result = null;

        Assert.True(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, Duplicant(), ref result));

        scenario.Component.SetDebrisOnly(true);
        Assert.False(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, Duplicant(), ref result));
        Assert.Same(scenario.DropPile, result);
    }

    [Fact]
    public void FetchPatchFindsAlternativeOnlyForFilteredErrands()
    {
        var scenario = new FetchScenario();
        Game.Instance.fetchManager = scenario.Manager;
        Pickupable result = null;

        Assert.False(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, Duplicant(), ref result));
        Assert.Same(scenario.Alternate, result);

        result = scenario.DropPile;
        Assert.False(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, Robot(), ref result));
        Assert.Same(scenario.Alternate, result);

        result = scenario.DropPile;
        Assert.False(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, null, ref result));
        Assert.Same(scenario.Alternate, result);

        var binChore = new FetchChore { destination = scenario.Bin };
        result = scenario.DropPile;
        Assert.True(DispenserFindFetchTargetPatch.Prefix(binChore, Duplicant(), ref result));
        Assert.Same(scenario.DropPile, result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SweeperKeepsItsOwnPickupSearchAndDispenserRestrictions(bool protectedDropTile)
    {
        var scenario = new FetchScenario();
        if (!protectedDropTile)
            DropTileRegistry.RemoveCell(10);
        Game.Instance.fetchManager = scenario.Manager;
        Pickupable result = null;

        Assert.True(DispenserFindFetchTargetPatch.Prefix(scenario.Chore, Sweeper(), ref result));
        Assert.Null(result);

        bool fetchable = true;
        Assert.Equal(!protectedDropTile, DispenserFetchablePickupPatch.Prefix(
            scenario.DropPile, scenario.Chore, scenario.Dispenser, ref fetchable));
        Assert.Equal(!protectedDropTile, fetchable);

        fetchable = true;
        var stored = new Pickupable { storage = scenario.Bin };
        Assert.False(DispenserFetchablePickupPatch.Prefix(
            stored, scenario.Chore, scenario.Dispenser, ref fetchable));
        Assert.False(fetchable);
    }

    [Fact]
    public void CachedExcludedTargetIsReconsideredOnlyForFilteredErrands()
    {
        var scenario = new FetchScenario();
        var context = new Chore.Precondition.Context
        {
            chore = scenario.Chore,
            consumerState = Duplicant(),
            data = scenario.DropPile
        };

        DispenserFetchPreconditionPatch.Prefix(ref context);
        Assert.Null(context.data);

        context.consumerState = Robot();
        context.data = scenario.DropPile;
        DispenserFetchPreconditionPatch.Prefix(ref context);
        Assert.Null(context.data);

        context.consumerState = Sweeper();
        context.data = scenario.DropPile;
        DispenserFetchPreconditionPatch.Prefix(ref context);
        Assert.Null(context.data);
    }

    [Fact]
    public void SharedFetchabilityCheckRejectsProtectedPickupForDispenserOnly()
    {
        var scenario = new FetchScenario();
        bool result = true;

        Assert.False(DispenserFetchablePickupPatch.Prefix(
            scenario.DropPile, scenario.Chore, scenario.Dispenser, ref result));
        Assert.False(result);

        result = true;
        Assert.True(DispenserFetchablePickupPatch.Prefix(
            scenario.DropPile, scenario.Chore, scenario.Bin, ref result));
        Assert.True(result);

        result = true;
        Assert.True(DispenserFetchablePickupPatch.Prefix(
            scenario.Alternate, scenario.Chore, scenario.Dispenser, ref result));
        Assert.True(result);
    }
}
