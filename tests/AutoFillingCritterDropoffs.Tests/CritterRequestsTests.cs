using AutoFillingCritterDropoffs;
using UnityEngine;

public sealed class CritterRequestsTests
{
    private readonly CritterRequests requests = new();

    public CritterRequestsTests()
    {
        Game.Instance = new Game();
        Grid.WorldIdx = new byte[100];
        MinionGroupProber.Instance = new MinionGroupProber();
        Components.Capturables.Items.Clear();
        Components.Pickupables.Items.Clear();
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
        DropOff(10, new CavityInfo(), stored: 7);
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

        wrongSpecies.GetComponent<KPrefabID>().PrefabTag = "Hatch";
        Grid.WorldIdx[31] = 0;
        Tick();

        Assert.Contains(MinionGroupProber.Instance.Checked,
            item => item.gameObject == wrongSpecies.gameObject);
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
        Capturable moving = Critter(32);
        moving.gameObject.AddComponent<Movable>().IsMarkedForMove = true;

        Tick();

        Assert.False(unreachable.IsMarkedForCapture);
        Assert.False(unwranglable.IsMarkedForCapture);
        Assert.False(moving.IsMarkedForCapture);
    }

    private void Tick() => requests.Sim1000ms(1f);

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

    private static Capturable Critter(int cell, string type = "Hatch", CavityInfo room = null)
    {
        var go = new GameObject { Cell = cell };
        go.AddComponent<KPrefabID>().PrefabTag = type;
        go.AddComponent<Prioritizable>();
        Pickupable pickup = go.AddComponent<Pickupable>();
        Capturable capturable = go.AddComponent<Capturable>();
        Components.Pickupables.Items.Add(pickup);
        Components.Capturables.Items.Add(capturable);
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
