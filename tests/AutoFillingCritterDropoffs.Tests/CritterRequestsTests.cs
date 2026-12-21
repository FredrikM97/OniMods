using AutoFillingCritterDropoffs;
using UnityEngine;

public sealed class CritterRequestsTests
{
    private readonly CritterRequests requests = new();

    public CritterRequestsTests()
    {
        CritterRequests.Reset();
        Game.Instance = new Game();
        GameClock.Instance = new GameClock();
        Grid.WorldIdx = new byte[100];
        MinionGroupProber.Instance = new MinionGroupProber();
        // The game clears Cmps and their events on every scene load.
        Components.Capturables = new Components.Cmps<Capturable>();
        Components.Pickupables.Items.Clear();
        requests.InitializeForTest();
    }

    [Fact]
    public void LargeShortageTreatsSameSpeciesAsDistinctCritters()
    {
        Grid.WorldIdx = new byte[500];
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 0);
        point.critterCapacity.creatureLimit = 80;
        var critters = Enumerable.Range(30, 200).Select(cell => Critter(cell)).ToArray();
        KPrefabID.HashLookups = 0;

        Tick();

        Assert.All(critters.Take(80), critter => Assert.True(critter.IsMarkedForCapture));
        Assert.All(critters.Skip(80), critter => Assert.False(critter.IsMarkedForCapture));
        Assert.Equal(0, KPrefabID.HashLookups);
    }

    [Fact]
    public void UnrequestedSpeciesAndWorldSkipCaptureAndRoomChecks()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable wrongSpecies = Critter(30, "Drecko");
        Capturable wrongWorld = Critter(31);
        Grid.WorldIdx[31] = 1;

        Tick();

        Assert.Equal(0, wrongSpecies.CapturabilityChecks);
        Assert.Equal(0, wrongWorld.CapturabilityChecks);
        Assert.DoesNotContain(30, Game.Instance.roomProber.Queries);
        Assert.DoesNotContain(31, Game.Instance.roomProber.Queries);

        // A grown-up critter is a new entity with its own prefab tag.
        Components.Capturables.Remove(wrongSpecies);
        Capturable grown = Critter(30);
        Tick();

        Assert.True(grown.IsMarkedForCapture);
    }

    [Fact]
    public void IndexTracksOnlyAcceptedSpeciesAndRefreshesWhenFiltersChange()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7);
        Capturable hatch = Critter(30);
        Capturable drecko = Critter(31, "Drecko");

        Tick();

        Assert.True(hatch.IsMarkedForCapture);
        Assert.Equal(0, drecko.gameObject.GetLookupCount<Pickupable>());
        Assert.Equal(0, drecko.gameObject.GetLookupCount<Movable>());
        Assert.Equal(0, drecko.gameObject.GetLookupCount<Prioritizable>());

        Capturable puft = Critter(32, "Puft");
        Assert.Equal(0, puft.gameObject.GetLookupCount<Pickupable>());

        point.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<string> { "Drecko" });
        Tick();

        Assert.False(hatch.IsMarkedForCapture);
        Assert.True(drecko.IsMarkedForCapture);
        Capturable newHatch = Critter(33);
        Assert.Equal(0, newHatch.gameObject.GetLookupCount<Pickupable>());
    }

    [Fact]
    public void EmptyFiltersStopTrackingUntilASpeciesIsAccepted()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7, types: Array.Empty<string>());
        Capturable hatch = Critter(30);

        Tick();

        Assert.Equal(0, Components.Capturables.AddSubscriberCount);
        Assert.Equal(0, hatch.gameObject.GetLookupCount<Pickupable>());

        point.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<string> { "Hatch" });
        Tick();
        Assert.True(hatch.IsMarkedForCapture);

        point.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<string>());
        Tick();
        Assert.False(hatch.IsMarkedForCapture);
        Assert.Equal(0, Components.Capturables.AddSubscriberCount);
    }

    [Fact]
    public void DoesNotRequestMatchingCrittersOnAnotherWorld()
    {
        Grid.WorldIdx = new byte[1200];
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable[] remote = Enumerable.Range(100, 1000).Select(cell =>
        {
            Grid.WorldIdx[cell] = 1;
            return Critter(cell);
        }).ToArray();

        Tick();
        Tick();

        Assert.All(remote, critter =>
        {
            Assert.False(critter.IsMarkedForCapture);
            Assert.Equal(0, critter.CapturabilityChecks);
        });
    }

    [Fact]
    public void MovingCritterToWorldAfterFailedSearchIsRetriedNextCycle()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable blocked = Critter(30);
        MinionGroupProber.Instance.Unreachable.Add(30);
        Grid.WorldIdx[40] = 1;
        Capturable transported = Critter(40);
        Game.Instance.roomProber.Rooms[31] = new CavityInfo();

        Tick();
        Assert.False(transported.IsMarkedForCapture);

        Pickupable pickup = transported.GetComponent<Pickupable>();
        pickup.UpdateCachedCell(31);
        Tick();

        Assert.False(transported.IsMarkedForCapture);
        GameClock.Instance.Cycle++;
        Tick();

        Assert.True(transported.IsMarkedForCapture);

        pickup.UpdateCachedCell(40);
        Tick();

        Assert.False(transported.IsMarkedForCapture);
    }

    [Fact]
    public void ManualCaptureArrivingFromAnotherWorldCountsTowardsDemand()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 8);
        Grid.WorldIdx[40] = 1;
        Capturable manual = Critter(40);
        manual.MarkForCapture(true);
        Capturable spare = Critter(30);
        Game.Instance.roomProber.Rooms[31] = new CavityInfo();
        Tick();

        manual.GetComponent<Pickupable>().UpdateCachedCell(31);
        point.critterCapacity.storedCreatureCount = 7;
        Tick();

        Assert.True(manual.IsMarkedForCapture);
        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void MatchingCrittersAreAssignedOnlyWithinTheirOwnWorld()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Grid.WorldIdx[20] = 1;
        DropOff(20, new CavityInfo(), stored: 4);
        Capturable[] local = Enumerable.Range(30, 5).Select(cell => Critter(cell)).ToArray();
        Capturable[] remote = Enumerable.Range(50, 5).Select(cell =>
        {
            Grid.WorldIdx[cell] = 1;
            return Critter(cell);
        }).ToArray();

        Tick();

        Assert.Single(local, critter => critter.IsMarkedForCapture);
        Assert.Equal(4, remote.Count(critter => critter.IsMarkedForCapture));
    }

    [Fact]
    public void WorldOwnershipChangesUseTheCurrentCell()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 8);
        Grid.WorldIdx[30] = 1;
        Capturable critter = Critter(30);
        critter.MarkForCapture(true);
        Capturable spare = Critter(31);
        Tick();

        Grid.WorldIdx[30] = 0;
        point.critterCapacity.storedCreatureCount = 7;
        Tick();

        Assert.True(critter.IsMarkedForCapture);
        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void CritterTrackingStartsAndStopsWithDropOffs()
    {
        Capturable critter = Critter(30);
        Tick();
        Assert.Equal(0, Components.Capturables.AddSubscriberCount);

        CreatureDeliveryPoint first = DropOff(10, new CavityInfo(), stored: 7);
        Tick();
        Assert.True(critter.IsMarkedForCapture);
        Assert.Equal(1, Components.Capturables.AddSubscriberCount);

        CreatureDeliveryPoint second = DropOff(20, new CavityInfo(), stored: 8);
        requests.Unregister(first);
        Assert.Equal(1, Components.Capturables.AddSubscriberCount);
        requests.Unregister(second);
        Assert.Equal(0, Components.Capturables.AddSubscriberCount);
        Tick();
        Assert.False(critter.IsMarkedForCapture);

        DropOff(20, new CavityInfo(), stored: 7);
        Tick();
        Assert.True(critter.IsMarkedForCapture);
        Assert.Equal(1, Components.Capturables.AddSubscriberCount);
    }

    [Fact]
    public void RemovingOneDropOffKeepsSpeciesAcceptedByAnother()
    {
        CreatureDeliveryPoint first = DropOff(10, new CavityInfo(), stored: 7);
        CreatureDeliveryPoint second = DropOff(20, new CavityInfo(), stored: 8);
        Capturable hatch = Critter(30);
        Tick();

        requests.Unregister(first);
        second.critterCapacity.storedCreatureCount = 7;
        Tick();

        Assert.True(hatch.IsMarkedForCapture);
        Assert.Equal(1, Components.Capturables.AddSubscriberCount);
    }

    [Fact]
    public void StartingTrackingDoesNotReplayAdditionsToOtherSubscribers()
    {
        int additions = 0;
        Components.Capturables.OnAdd += _ => additions++;
        Critter(30);
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7);

        Tick();

        Assert.Equal(1, additions);
        requests.Unregister(point);
        Critter(31);
        Assert.Equal(2, additions);
    }

    [Fact]
    public void ResetUnsubscribesFromCritterAdditions()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Critter(30);
        Tick();

        CritterRequests.Reset();

        Assert.Equal(0, Components.Capturables.AddSubscriberCount);
        Assert.Null(CritterRequests.Instance);
    }

    [Fact]
    public void SmallShortageStopsCheckingOnceEnoughCrittersAreFound()
    {
        Grid.WorldIdx = new byte[500];
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable[] critters = Enumerable.Range(30, 200).Select(cell => Critter(cell)).ToArray();

        Tick();

        Assert.Single(critters, critter => critter.IsMarkedForCapture);
        Assert.Equal(2, critters.Sum(critter => critter.CapturabilityChecks));
    }

    [Fact]
    public void ManualCaptureLateInTheListStillCoversTheShortage()
    {
        Grid.WorldIdx = new byte[500];
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable[] critters = Enumerable.Range(30, 200).Select(cell => Critter(cell)).ToArray();
        critters[^1].MarkForCapture(true);

        Tick();

        Assert.Single(critters, critter => critter.IsMarkedForCapture);
        Assert.True(critters[^1].IsMarkedForCapture);
    }

    [Fact]
    public void BaggedCritterWithPickupAddedAfterRegistrationCountsTowardsDemand()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 8);
        Capturable bagged = Critter(30, addPickup: false);
        Capturable spare = Critter(31);
        Tick();

        bagged.gameObject.Cell = 40;
        Grid.WorldIdx[40] = 1;
        bagged.gameObject.AddComponent<Pickupable>().CachedCellOverride = 30;
        Bag(bagged);
        point.critterCapacity.storedCreatureCount = 7;
        Tick();

        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void FailedSearchWaitsForTheNextCycleOrANewCritter()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable blocked = Critter(30);
        MinionGroupProber.Get().Unreachable.Add(30);
        Tick();
        MinionGroupProber.Get().Unreachable.Clear();

        Tick();

        Assert.Equal(1, blocked.CapturabilityChecks);
        Assert.False(blocked.IsMarkedForCapture);

        GameClock.Instance.Cycle++;
        Tick();

        Assert.True(blocked.IsMarkedForCapture);

        blocked.MarkForCapture(false);
        Components.Capturables.Remove(blocked);
        MinionGroupProber.Get().Unreachable.Add(30);
        Tick();
        Capturable born = Critter(31);
        Tick();

        Assert.True(born.IsMarkedForCapture);
    }

    [Fact]
    public void CrittersInTheirOwnStableSkipTheCapturabilityCheck()
    {
        var stable = new CavityInfo();
        DropOff(10, stable, stored: 8);
        DropOff(20, new CavityInfo(), stored: 7);
        Capturable housed = Critter(30, room: stable);

        Tick();

        Assert.Equal(0, housed.CapturabilityChecks);
        Assert.False(housed.IsMarkedForCapture);
    }

    [Fact]
    public void HousedCrittersAreCheckedOncePerCycleEvenWhenSearchesSucceed()
    {
        Grid.WorldIdx = new byte[500];
        var stable = new CavityInfo();
        DropOff(10, stable, stored: 8);
        CreatureDeliveryPoint target = DropOff(20, new CavityInfo(), stored: 7);
        int[] housedCells = Enumerable.Range(100, 50).ToArray();
        foreach (int cell in housedCells)
            Critter(cell, room: stable);
        Capturable first = Critter(30);
        Capturable second = Critter(31);

        Tick();
        target.critterCapacity.storedCreatureCount = 6;
        Tick();

        Assert.True(first.IsMarkedForCapture);
        Assert.True(second.IsMarkedForCapture);
        Assert.All(housedCells, cell =>
            Assert.Single(Game.Instance.roomProber.Queries, query => query == cell));

        GameClock.Instance.Cycle++;
        target.critterCapacity.storedCreatureCount = 5;
        Tick();

        Assert.All(housedCells, cell =>
            Assert.Equal(2, Game.Instance.roomProber.Queries.Count(query => query == cell)));
    }

    [Fact]
    public void RemovedCritterLeavesTheSpeciesIndex()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable removed = Critter(30);
        Tick();
        Assert.True(removed.IsMarkedForCapture);

        Components.Capturables.Remove(removed);
        Capturable replacement = Critter(31);
        Tick();

        Assert.False(removed.IsMarkedForCapture);
        Assert.True(replacement.IsMarkedForCapture);
    }

    [Fact]
    public void UnchangedAutomaticOrderIsNotReappliedButPriorityChangesAre()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7);
        Capturable critter = Critter(30);
        Tick();
        Tick();
        Assert.Equal(1, critter.MarkCalls);

        point.GetComponent<Prioritizable>().Priority = new PrioritySetting { Value = 9 };
        Tick();

        Assert.Equal(2, critter.MarkCalls);
        Assert.Equal(9, critter.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void RegisteredDropOffReadsInPlaceFilterChanges()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7);
        Capturable hatch = Critter(30);
        Capturable drecko = Critter(31, "Drecko");
        Tick();
        point.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<string> { "Drecko" });

        Tick();

        Assert.False(hatch.IsMarkedForCapture);
        Assert.True(drecko.IsMarkedForCapture);
    }

    [Fact]
    public void RemovingDropOffUnsubscribesAndInvalidatesProtectedRooms()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        var room = new CavityInfo();
        CreatureDeliveryPoint removed = DropOff(20, room, stored: 8);
        Capturable critter = Critter(30, room: room);
        Tick();
        Assert.False(critter.IsMarkedForCapture);

        requests.Unregister(removed);
        Tick();

        Assert.Null(removed.GetComponent<TreeFilterable>().OnFilterChanged);
        Assert.True(critter.IsMarkedForCapture);
    }

    [Fact]
    public void RequestsOnlyMatchingCrittersNeededForTheShortageAcrossRepeatedScans()
    {
        DropOff(10, new CavityInfo(), stored: 6);
        Capturable first = Critter(30);
        Capturable second = Critter(31);
        Capturable spare = Critter(32);
        Capturable wrongType = Critter(33, "Drecko");

        Tick();
        Tick();

        Assert.True(first.IsMarkedForCapture);
        Assert.True(second.IsMarkedForCapture);
        Assert.False(spare.IsMarkedForCapture);
        Assert.False(wrongType.IsMarkedForCapture);
    }

    [Fact]
    public void MatchingDropOffProtectsItsRoomEvenWhenFullAndDisabled()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        var protectedRoom = new CavityInfo();
        CreatureDeliveryPoint protectedDropOff = DropOff(20, protectedRoom, stored: 8);
        protectedDropOff.Operational = false;
        Capturable protectedCritter = Critter(21, room: protectedRoom);
        var wrongRoom = new CavityInfo();
        DropOff(40, wrongRoom, stored: 8, types: new[] { "Drecko" });
        Capturable misplaced = Critter(41, room: wrongRoom);

        Tick();

        Assert.False(protectedCritter.IsMarkedForCapture);
        Assert.True(misplaced.IsMarkedForCapture);
    }

    [Theory]
    [InlineData(false, true, 7, false)]
    [InlineData(true, false, 7, false)]
    [InlineData(true, true, 8, false)]
    [InlineData(true, true, 7, true)]
    public void DoesNotRequestForInactiveUnreachableFullOrOtherWorldDropOffs(
        bool operational, bool reachable, int stored, bool otherWorld)
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored);
        point.Operational = operational;
        if (!reachable)
            MinionGroupProber.Get().Unreachable.Add(10);
        Capturable critter = Critter(30);
        if (otherWorld)
            Grid.WorldIdx[30] = 1;

        Tick();

        Assert.False(critter.IsMarkedForCapture);
    }

    [Fact]
    public void IncomingDeliveriesAndBaggedCrittersCountOnceTowardTheShortage()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 5);
        Capturable incoming = Critter(30);
        Bag(incoming);
        point.Fetches.Add(new FetchOrder2
        {
            Chores = { new FetchChore { fetchTarget = incoming.GetComponent<Pickupable>() } }
        });
        Bag(Critter(31));
        Capturable needed = Critter(32);
        Capturable spare = Critter(33);

        Tick();

        Assert.True(needed.IsMarkedForCapture);
        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void BaggedCritterAlreadyInDestinationRoomPreventsUnneededWrangling()
    {
        var room = new CavityInfo();
        DropOff(10, room, stored: 7);
        Bag(Critter(11, room: room));
        Capturable spare = Critter(30);

        Tick();

        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void DropOffsWithOverlappingFiltersShareTheirRoomsIncomingCritter()
    {
        var room = new CavityInfo();
        DropOff(10, room, stored: 7);
        DropOff(11, room, stored: 7, types: new[] { "Hatch", "Drecko" });
        Capturable hatch = Critter(30);
        Capturable drecko = Critter(31, "Drecko");

        Tick();

        Assert.True(hatch.IsMarkedForCapture);
        Assert.False(drecko.IsMarkedForCapture);
    }

    [Fact]
    public void SkipsTheCritterScanWhileEveryDropOffIsFull()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 8);
        Capturable critter = Critter(30);

        Tick();

        Assert.DoesNotContain(MinionGroupProber.Instance.Checked,
            checkedItem => checkedItem.gameObject == critter.gameObject);
        Assert.False(critter.IsMarkedForCapture);

        point.critterCapacity.storedCreatureCount = 7;
        Tick();

        Assert.True(critter.IsMarkedForCapture);
    }

    [Fact]
    public void ScansOnlyCrittersNotEveryItemInTheWorld()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable bagged = Critter(30);
        Bag(bagged);
        // An item without a game object throws if the scan touches it.
        Components.Pickupables.Items.Add(new Pickupable());

        Tick();

        Assert.Contains(MinionGroupProber.Instance.Checked, item => item.gameObject == bagged.gameObject);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkipsReachabilityChecksForWrongSpeciesAndWorld(bool bagged)
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 7);
        Capturable wrongSpecies = Critter(30, "Drecko");
        Capturable wrongWorld = Critter(31);
        Grid.WorldIdx[31] = 1;
        if (bagged)
        {
            Bag(wrongSpecies);
            Bag(wrongWorld);
        }

        Tick();

        Assert.DoesNotContain(MinionGroupProber.Instance.Checked,
            item => item.gameObject == wrongSpecies.gameObject || item.gameObject == wrongWorld.gameObject);

        Components.Capturables.Remove(wrongSpecies);
        Capturable grown = Critter(30);
        if (bagged)
            Bag(grown);
        Grid.WorldIdx[31] = 0;
        wrongWorld.GetComponent<Pickupable>().UpdateCachedCell(31);
        point.critterCapacity.storedCreatureCount = 6;
        Tick();

        Assert.Contains(MinionGroupProber.Instance.Checked,
            item => item.gameObject == grown.gameObject);
        Assert.Contains(MinionGroupProber.Instance.Checked,
            item => item.gameObject == wrongWorld.gameObject);
    }

    [Fact]
    public void ReadsCritterRoomOncePerScanAndRefreshesItAfterMovement()
    {
        var destinationRoom = new CavityInfo();
        DropOff(10, destinationRoom, stored: 0);
        DropOff(20, new CavityInfo(), stored: 0);
        Capturable critter = Critter(30);

        Tick();

        Assert.True(critter.IsMarkedForCapture);
        Assert.Single(Game.Instance.roomProber.Queries, cell => cell == 30);

        Game.Instance.roomProber.Rooms[30] = destinationRoom;
        Tick();

        Assert.False(critter.IsMarkedForCapture);
        Assert.Equal(2, Game.Instance.roomProber.Queries.Count(cell => cell == 30));
    }

    [Fact]
    public void CancelsOnlyAutomaticOrdersWhenTheRoomFills()
    {
        CreatureDeliveryPoint point = DropOff(10, new CavityInfo(), stored: 6);
        Capturable manual = Critter(30);
        manual.MarkForCapture(true, new PrioritySetting { Value = 3 });
        Capturable automatic = Critter(31);
        Tick();
        Assert.True(automatic.IsMarkedForCapture);

        point.critterCapacity.storedCreatureCount = 8;
        Tick();

        Assert.False(automatic.IsMarkedForCapture);
        Assert.True(manual.IsMarkedForCapture);
        Assert.Equal(3, manual.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void UsesHighestDropOffPriorityForCompetingRequests()
    {
        DropOff(10, new CavityInfo(), stored: 7, priority: 2);
        DropOff(20, new CavityInfo(), stored: 7, priority: 9);
        Capturable critter = Critter(30);

        Tick();

        Assert.True(critter.IsMarkedForCapture);
        Assert.Equal(9, critter.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void PrefersExistingCaptureOverANewOrderWithTheSameAlternatives()
    {
        DropOff(10, new CavityInfo(), stored: 7);
        Capturable unmarked = Critter(30);
        Capturable existing = Critter(31);
        existing.MarkForCapture(true, new PrioritySetting { Value = 3 });
        Capturable spare = Critter(32);

        Tick();

        Assert.False(unmarked.IsMarkedForCapture);
        Assert.True(existing.IsMarkedForCapture);
        Assert.Equal(3, existing.GetComponent<Prioritizable>().Priority.Value);
        Assert.False(spare.IsMarkedForCapture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CountsActiveFetchForItsActualDestination(bool alreadyCarried)
    {
        DropOff(10, new CavityInfo(), stored: 7, priority: 9);
        CreatureDeliveryPoint destination = DropOff(20, new CavityInfo(), stored: 7, priority: 5);
        Capturable incoming = Critter(30);
        Bag(incoming);
        Capturable needed = Critter(31);
        Capturable spare = Critter(32);
        var fetcher = new GameObject { Cell = 30 };
        Storage inventory = fetcher.AddComponent<Storage>();
        ChoreDriver driver = fetcher.AddComponent<ChoreDriver>();
        var area = new FetchAreaChore();
        driver.CurrentChore = area;
        var chore = new FetchChore { fetcher = fetcher };
        chore.tags.Add("Hatch");
        area.smi.deliveries.Add(new FetchAreaChore.StatesInstance.Delivery
        {
            chore = chore,
            destination = destination.GetComponent<Storage>()
        });
        if (alreadyCarried)
            inventory.items.Add(incoming.gameObject);
        else
            area.smi.reservations.Add(new FetchAreaChore.StatesInstance.Reservation
            {
                pickupable = incoming.GetComponent<Pickupable>()
            });
        destination.Fetches.Add(new FetchOrder2 { Chores = { chore } });

        Tick();

        Assert.True(needed.IsMarkedForCapture);
        Assert.Equal(9, needed.GetComponent<Prioritizable>().Priority.Value);
        Assert.False(spare.IsMarkedForCapture);
    }

    [Fact]
    public void FlexibleDropOffUsesCritterNotNeededByMoreSelectiveDropOff()
    {
        DropOff(10, new CavityInfo(), stored: 7, priority: 9, types: new[] { "Hatch", "Drecko" });
        DropOff(20, new CavityInfo(), stored: 7, priority: 5);
        Capturable hatch = Critter(30);
        Capturable drecko = Critter(31, "Drecko");

        Tick();
        Tick();

        Assert.True(hatch.IsMarkedForCapture);
        Assert.Equal(5, hatch.GetComponent<Prioritizable>().Priority.Value);
        Assert.True(drecko.IsMarkedForCapture);
        Assert.Equal(9, drecko.GetComponent<Prioritizable>().Priority.Value);

        hatch.MarkForCapture(false);
        Bag(hatch);
        Tick();

        Assert.True(drecko.IsMarkedForCapture);
        Assert.Equal(9, drecko.GetComponent<Prioritizable>().Priority.Value);
    }

    [Fact]
    public void RecountsAlternativesWhenSharedRoomDropOffBecomesFull()
    {
        var room = new CavityInfo();
        DropOff(10, room, stored: 6, types: new[] { "Hatch", "Drecko" });
        Capturable firstHatch = Critter(30);
        Capturable secondHatch = Critter(31);
        Capturable drecko = Critter(32, "Drecko");

        Tick();

        Assert.True(firstHatch.IsMarkedForCapture);
        Assert.True(secondHatch.IsMarkedForCapture);
        Assert.False(drecko.IsMarkedForCapture);
        secondHatch.GetComponent<Prioritizable>().Priority = new PrioritySetting { Value = 2 };

        DropOff(20, room, stored: 7, priority: 9, types: new[] { "Hatch" });
        Tick();

        Assert.True(secondHatch.IsMarkedForCapture);
        Assert.Equal(5, secondHatch.GetComponent<Prioritizable>().Priority.Value);
        Assert.False(drecko.IsMarkedForCapture);
    }

    [Fact]
    public void LeavesUnreachableUnwranglableAndManuallyMovingCrittersAlone()
    {
        DropOff(10, new CavityInfo(), stored: 0);
        Capturable unreachable = Critter(30);
        MinionGroupProber.Get().Unreachable.Add(30);
        Capturable unwranglable = Critter(31);
        unwranglable.allowCapture = false;
        Capturable moving = Critter(32, moving: true);

        Tick();

        Assert.False(unreachable.IsMarkedForCapture);
        Assert.False(unwranglable.IsMarkedForCapture);
        Assert.False(moving.IsMarkedForCapture);
    }

    private void Tick() => requests.Sim4000ms(4f);

    private CreatureDeliveryPoint DropOff(int cell, CavityInfo room, int stored,
        int priority = 5, string[] types = null)
    {
        var go = new GameObject { Cell = cell };
        go.AddComponent<TreeFilterable>().Tags.UnionWith(types ?? new[] { "Hatch" });
        go.AddComponent<Prioritizable>().Priority = new PrioritySetting { Value = priority };
        go.AddComponent<Storage>();
        BaggableCritterCapacityTracker capacity = go.AddComponent<BaggableCritterCapacityTracker>();
        capacity.creatureLimit = 8;
        capacity.storedCreatureCount = stored;
        CreatureDeliveryPoint point = go.AddComponent<CreatureDeliveryPoint>();
        Game.Instance.roomProber.Rooms[cell] = room;
        requests.Register(point);
        return point;
    }

    private static Capturable Critter(int cell, string type = "Hatch", CavityInfo room = null,
        bool moving = false, bool addPickup = true)
    {
        var go = new GameObject { Cell = cell };
        go.AddComponent<KPrefabID>().PrefabTag = type;
        // Prefab components exist before Capturable registers itself.
        if (moving)
            go.AddComponent<Movable>().IsMarkedForMove = true;
        go.AddComponent<Prioritizable>();
        Pickupable pickup = addPickup ? go.AddComponent<Pickupable>() : null;
        Capturable capturable = go.AddComponent<Capturable>();
        if (pickup != null)
            Components.Pickupables.Items.Add(pickup);
        Components.Capturables.Add(capturable);
        Game.Instance.roomProber.Rooms[cell] = room ?? new CavityInfo();
        return capturable;
    }

    private static void Bag(Capturable capturable)
    {
        capturable.GetComponent<KPrefabID>().Tags.UnionWith(new[]
        {
            GameTags.Creatures.Bagged, GameTags.Creatures.Deliverable
        });
    }
}
