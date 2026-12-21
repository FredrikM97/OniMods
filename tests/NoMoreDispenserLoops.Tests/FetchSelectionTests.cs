public sealed class FetchSelectionTests : RegistryTest
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrefabFilteringOnlySkipsUnrelatedMatchIdGroups(bool matchId)
    {
        var scenario = new FetchScenario();
        scenario.Chore.criteria = matchId ? FetchChore.MatchCriteria.MatchID : FetchChore.MatchCriteria.MatchTags;
        scenario.Chore.tags.Add(1);
        var unrelated = new FetchManager.FetchablesByPrefabId();
        scenario.Manager.prefabIdToFetchables.Add(99, unrelated);

        Assert.Same(scenario.Alternate, scenario.FindTarget());

        Assert.Equal(matchId ? 0 : 1, unrelated.RepresentativeReads);
        Assert.Equal(matchId ? 0 : 1, scenario.Manager.prefabIdToFetchables.Enumerations);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoExcludedRepresentativesSkipsFallbackSearch(bool emptyPickupList)
    {
        var scenario = new FetchScenario();
        DropTileRegistry.RemoveCell(10);
        scenario.DropPile.Allowed = false;
        scenario.Other.Allowed = false;
        if (emptyPickupList)
        {
            scenario.Manager.pickups.Clear();
            scenario.Group.finalPickups.Clear();
        }
        scenario.Group.RepresentativeReads = 0;

        Assert.Null(scenario.FindTarget());

        Assert.Equal(0, scenario.Group.RepresentativeReads);
        Assert.Equal(0, scenario.Manager.prefabIdToFetchables.Enumerations);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyOrMissingRequestedMaterialSkipsRegistryEnumeration(bool requestMissingMaterial)
    {
        var scenario = new FetchScenario();
        scenario.Chore.criteria = FetchChore.MatchCriteria.MatchID;
        if (requestMissingMaterial)
            scenario.Chore.tags.Add(99);
        scenario.Other.Allowed = false;
        scenario.Group.RepresentativeReads = 0;

        Assert.Null(scenario.FindTarget());

        Assert.Equal(0, scenario.Group.RepresentativeReads);
        Assert.Equal(0, scenario.Manager.prefabIdToFetchables.Enumerations);
    }

    [Fact]
    public void MultipleRequestedMaterialsPreserveRegistryTieOrder()
    {
        var scenario = new FetchScenario();
        scenario.Chore.criteria = FetchChore.MatchCriteria.MatchID;
        scenario.Chore.tags.UnionWith(new[] { 2, 1 });
        scenario.DropPile.KPrefabID.PrefabTag = 1;
        scenario.Alternate.KPrefabID.PrefabTag = 1;
        scenario.Other.KPrefabID.PrefabTag = 2;
        var otherExcluded = new Pickupable { cachedCell = 10, KPrefabID = new KPrefabID { PrefabTag = 2 } };
        var otherAlternate = new Pickupable { cachedCell = 13, KPrefabID = new KPrefabID { PrefabTag = 2 } };
        var group = new FetchManager.FetchablesByPrefabId();
        var excluded = FetchScenario.Candidate(otherExcluded, 1);
        group.finalPickups.Add(excluded);
        group.eligible.AddRange(new[] { excluded, FetchScenario.Candidate(otherAlternate, 3) });
        group.costs.Add(10, 1);
        group.costs.Add(13, 3);
        scenario.Manager.prefabIdToFetchables.Add(2, group);
        scenario.Manager.pickups.Insert(1, excluded);

        Assert.Same(scenario.Alternate, scenario.FindTarget());
        Assert.Equal(1, scenario.Manager.prefabIdToFetchables.Enumerations);
    }

    [Fact]
    public void RecoversAlternativeWhenGameSelectedAnExcludedRepresentative()
    {
        var scenario = new FetchScenario();
        Assert.Same(scenario.Alternate, scenario.FindTarget());
    }

    [Fact]
    public void RetainsCloserOriginalCandidate()
    {
        var scenario = new FetchScenario();
        scenario.Group.costs[11] = 8;
        Assert.Same(scenario.Other, scenario.FindTarget());
    }

    [Fact]
    public void IgnoresUnreachableAndUnsuitableAlternatives()
    {
        var scenario = new FetchScenario();
        scenario.Group.costs[11] = -1;
        Assert.Same(scenario.Other, scenario.FindTarget());

        scenario.Group.costs[11] = 3;
        scenario.Alternate.Allowed = false;
        Assert.Same(scenario.Other, scenario.FindTarget());

        var farther = new Pickupable { cachedCell = 13 };
        scenario.Group.eligible.Add(FetchScenario.Candidate(farther, 4));
        scenario.Group.costs.Add(13, 4);
        Assert.Same(farther, scenario.FindTarget());
    }

    [Fact]
    public void ReturnsNoTargetWhenAlternativesAreUnreachable()
    {
        var scenario = new FetchScenario();
        scenario.Manager.pickups.Clear();
        scenario.Group.costs[11] = -1;
        Assert.Null(scenario.FindTarget());
    }

    [Fact]
    public void EqualCostAlternativesPreferQualityThenFreshness()
    {
        var scenario = new FetchScenario();
        var betterQuality = new Pickupable { cachedCell = 13 };
        var fresher = new Pickupable { cachedCell = 14 };
        scenario.Group.eligible.Add(FetchScenario.Candidate(betterQuality, 3, quality: 2, freshness: 1));
        scenario.Group.eligible.Add(FetchScenario.Candidate(fresher, 3, quality: 2, freshness: 2));
        scenario.Group.costs.Add(13, 3);
        scenario.Group.costs.Add(14, 3);

        Assert.Same(fresher, scenario.FindTarget());
    }

    [Fact]
    public void MultipleGroupsMatchTagAndPriorityAndPreserveTieOrder()
    {
        var scenario = new FetchScenario();
        var (manager, priorityThree, priorityOne) = MultipleGroups(scenario);

        Assert.Same(priorityThree, DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore));
        priorityThree.Allowed = false;
        Assert.Same(priorityOne, DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore));
        manager.pickups[manager.pickups.Count - 1] = FetchScenario.Candidate(scenario.Other, 5, tag: 5, priority: 2);
        Assert.Same(scenario.Other, DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore));
    }

    [Theory]
    [InlineData(false, -1)]
    [InlineData(false, 8)]
    [InlineData(true, -1)]
    [InlineData(true, 8)]
    public void RejectedAlternativesDoNotReadDropOwnerPriority(bool multipleGroups, int cost)
    {
        var scenario = new FetchScenario();
        var source = new UnityEngine.GameObject
        {
            Cell = 20,
            Storage = new Storage { Id = 20 },
            Dispenser = new ObjectDispenser { dropOffset = new CellOffset { Value = 1 } },
            Prioritizable = new Prioritizable { Priority = new PrioritySetting { Value = 4 } }
        };
        var component = new NoMoreDispenserLoopsComponent { gameObject = source };
        component.SetCheckboxValue(true);
        component.SetAllowHigherPriority(true);
        component.TestPrefabInit();
        component.TestSpawn();
        var manager = scenario.Manager;
        var group = scenario.Group;
        var expected = scenario.Alternate;
        if (multipleGroups)
        {
            var groups = MultipleGroups(scenario);
            manager = groups.Manager;
            group = manager.prefabIdToFetchables[5];
            expected = groups.PriorityThree;
        }
        group.eligible.Add(FetchScenario.Candidate(new Pickupable { cachedCell = 21 }, 8,
            tag: multipleGroups ? 5 : 1, priority: multipleGroups ? 3 : 1));
        group.costs.Add(21, cost);
        source.Prioritizable.Reads = 0;

        Assert.Same(expected, DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore));
        Assert.Equal(0, source.Prioritizable.Reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarmedUpSelectionDoesNotAllocate(bool multipleGroups)
    {
        var scenario = new FetchScenario();
        var manager = multipleGroups ? MultipleGroups(scenario).Manager : scenario.Manager;
        for (int i = 0; i < 100; i++)
            DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++)
            DispenserFetchFilter.FindTarget(manager, scenario.Dispenser, scenario.Chore);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private static (FetchManager Manager, Pickupable PriorityThree, Pickupable PriorityOne) MultipleGroups(FetchScenario scenario)
    {
        var manager = new FetchManager();
        var group = new FetchManager.FetchablesByPrefabId();
        var priorityThree = new Pickupable { cachedCell = 16 };
        var priorityOne = new Pickupable { cachedCell = 14 };
        var retained = FetchScenario.Candidate(scenario.Other, 10, tag: 5, priority: 2);
        group.finalPickups.Add(FetchScenario.Candidate(scenario.DropPile, 1, tag: int.MinValue));
        group.finalPickups.Add(FetchScenario.Candidate(scenario.DropPile, 1, tag: 5, priority: 3));
        group.finalPickups.Add(retained);
        group.finalPickups.Add(FetchScenario.Candidate(scenario.DropPile, 1, tag: 5, priority: 1));
        group.finalPickups.Add(FetchScenario.Candidate(scenario.DropPile, 1, tag: int.MaxValue));
        group.eligible.Add(FetchScenario.Candidate(priorityOne, 5, tag: 5, priority: 1));
        group.eligible.Add(FetchScenario.Candidate(new Pickupable { cachedCell = 15 }, 1, tag: 5, priority: 2));
        group.eligible.Add(FetchScenario.Candidate(priorityThree, 5, tag: 5, priority: 3));
        group.eligible.Add(FetchScenario.Candidate(new Pickupable { cachedCell = 17 }, 1, tag: 6, priority: 3));
        group.costs.Add(14, 5);
        group.costs.Add(15, 1);
        group.costs.Add(16, 5);
        group.costs.Add(17, 1);
        manager.prefabIdToFetchables.Add(5, group);
        manager.pickups.Add(group.finalPickups[0]);
        manager.pickups.Add(group.finalPickups[1]);
        manager.pickups.Add(group.finalPickups[3]);
        manager.pickups.Add(group.finalPickups[4]);
        manager.pickups.Add(retained);
        return (manager, priorityThree, priorityOne);
    }
}
