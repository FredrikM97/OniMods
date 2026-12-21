using DuplicantFootprints;
using System.Runtime.CompilerServices;

public sealed class HistoryTests
{
    public HistoryTests()
    {
        GameClock.Instance = new GameClock();
        Array.Clear(Grid.WorldIdx);
        FootprintsOptions.Cycles = 5;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void RetainsCurrentCycleAndExactlyTheConfiguredNumberOfCycles(int window)
    {
        var history = new FootprintsHistory();
        FootprintsOptions.Cycles = window;
        for (int cycle = 10; cycle <= 20; cycle++)
        {
            GameClock.Instance.Cycle = cycle;
            history.Record(1, 10, 2f, true, true);
        }

        Totals traffic = history.GetSnapshot(1, 0).Cells[10];

        Assert.Equal(window, traffic.Crossings);
        Assert.Equal(window * 2f, traffic.Seconds);
        Assert.Equal(window * 2f, traffic.MovingSeconds);
        GameClock.Instance.Cycle += window;
        Assert.Empty(history.GetSnapshot(null, 0).Cells);
    }

    [Fact]
    public void WarmViewsApplyNewRecordsWithoutRescanningRetainedHistory()
    {
        int worldLookups = 0;
        var store = new HistoryStore(new Dictionary<int, DuplicantFootprintHistory>(), _ =>
        {
            worldLookups++;
            return 0;
        });
        for (int cycle = 10; cycle < 15; cycle++)
        {
            for (int cell = 0; cell < 100; cell++)
                store.Record(1, cell, cycle, 5, 1f, false, true);
        }
        Snapshot oldColony = store.GetSnapshot(null, 0);
        Snapshot oldIndividual = store.GetSnapshot(1, 0);
        worldLookups = 0;

        store.Record(1, 0, 14, 5, 2f, true, true);
        Snapshot colony = store.GetSnapshot(null, 0);
        Snapshot individual = store.GetSnapshot(1, 0);

        Assert.Equal(1, worldLookups);
        Assert.Equal(502f, colony.Totals.Seconds);
        Assert.Equal(colony.Totals.Seconds, individual.Totals.Seconds);
        Assert.Equal(500f, oldColony.Totals.Seconds);
        Assert.Equal(500f, oldIndividual.Totals.Seconds);

        store.Prune(15, 5);
        Assert.Equal(402f, store.GetSnapshot(null, 0).Totals.Seconds);
        Assert.Equal(402f, store.GetSnapshot(1, 0).Totals.Seconds);
    }

    [Fact]
    public void WorldChangesAndClosingViewsDiscardAggregatesWithoutDiscardingHistory()
    {
        int world = 0;
        var store = new HistoryStore(new Dictionary<int, DuplicantFootprintHistory>(), _ => world);
        store.Record(1, 10, 10, 5, 2f, true, true);
        Snapshot original = store.GetSnapshot(null, 0);
        store.GetSnapshot(1, 0);
        store.GetSummary(1, 0);

        world = 1;
        store.InvalidateWorlds();

        Assert.Empty(store.GetSnapshot(null, 0).Cells);
        Assert.Equal(2f, store.GetSnapshot(1, 1).Totals.Seconds);
        Assert.Equal(2f, store.GetSummary(1, 1).Seconds);
        store.ReleaseViewCaches();
        store.Record(1, 10, 10, 5, 3f, false, true);
        Assert.Equal(5f, store.GetSnapshot(null, 1).Totals.Seconds);
        Assert.Equal(2f, original.Totals.Seconds);
    }

    [Fact]
    public void SeparatesDuplicantsAndWorldsButCanCombineColonyTraffic()
    {
        var history = new FootprintsHistory();
        Grid.WorldIdx[11] = 1;
        history.Record(1, 10, 2f, true, true);
        history.Record(1, 10, 3f, false, false);
        history.Record(2, 10, 7f, false, true);
        history.Record(1, 11, 9f, true, true);

        Totals individual = Assert.Single(history.GetSnapshot(1, 0).Cells).Value;
        Totals colony = Assert.Single(history.GetSnapshot(null, 0).Cells).Value;
        Totals otherWorld = Assert.Single(history.GetSnapshot(1, 1).Cells).Value;

        Assert.Equal(5f, individual.Seconds);
        Assert.Equal(2f, individual.MovingSeconds);
        Assert.Equal(1, individual.Crossings);
        Assert.Equal(12f, colony.Seconds);
        Assert.Equal(2f, colony.MovingSeconds);
        Assert.Equal(2, colony.Crossings);
        Assert.Equal(9f, otherWorld.Seconds);
        Assert.Empty(history.GetSnapshot(3, 0).Cells);
    }

    [Fact]
    public void ReducingWindowDiscardsOlderHistoryPermanently()
    {
        var history = new FootprintsHistory();
        FootprintsOptions.Cycles = 10;
        GameClock.Instance.Cycle = 10;
        history.Record(1, 10, 2f, false, true);
        GameClock.Instance.Cycle = 14;
        history.Record(1, 11, 3f, false, true);
        Assert.Equal(2, history.GetSnapshot(null, 0).Cells.Count);

        FootprintsOptions.Cycles = 1;
        history.Sim1000ms(1f);
        FootprintsOptions.Cycles = 10;

        Assert.Equal(11, Assert.Single(history.GetSnapshot(null, 0).Cells).Key);
    }

    [Fact]
    public void ReusesSnapshotsUntilRelevantHistoryChangesWithoutMutatingPublishedData()
    {
        var history = new FootprintsHistory();
        history.Record(1, 10, 2f, true, true);
        Snapshot original = history.GetSnapshot(1, 0);
        Snapshot colony = history.GetSnapshot(null, 0);
        Assert.Same(original, history.GetSnapshot(1, 0));

        history.Record(2, 10, 3f, false, true);
        Assert.Same(original, history.GetSnapshot(1, 0));
        Assert.NotSame(colony, history.GetSnapshot(null, 0));

        history.Record(1, 10, 5f, false, true);
        Snapshot updated = history.GetSnapshot(1, 0);
        Assert.NotSame(original, updated);
        Assert.Equal(2f, original.Cells[10].Seconds);
        Assert.Equal(7f, updated.Cells[10].Seconds);
        Assert.Equal(2f, updated.Cells[10].MovingSeconds);
    }

    [Fact]
    public void AttachesToExistingSavedRecordsAndKeepsSummaryCachesCorrectThroughExpiry()
    {
        var saved = new Dictionary<int, DuplicantFootprintHistory>
        {
            [42] = new DuplicantFootprintHistory
            {
                Cycles = new Dictionary<int, CycleFootprints>
                {
                    [10] = new CycleFootprints
                    {
                        Cells = new Dictionary<int, CellFootprints>
                        {
                            [5] = new CellFootprints { Crossings = 3, Seconds = 10f, MovingSeconds = 4f }
                        }
                    }
                }
            }
        };
        var store = new HistoryStore(saved, _ => 0);
        store.Prune(10, 5);
        Assert.Equal(10f, store.GetSummary(42, 0).Seconds);
        store.Record(42, 5, 10, 5, 2f, true, true);
        Assert.Equal(12f, store.GetSummary(42, 0).Seconds);
        Assert.Equal(6f, store.GetSummary(42, 0).MovingSeconds);
        Assert.Equal(1, store.RecordCount);
        Assert.Equal(4, saved[42].Cycles[10].Cells[5].Crossings);
        Snapshot previous = store.GetSnapshot(42, 0);

        store.Prune(15, 5);

        Assert.Equal(0, store.RecordCount);
        Assert.Empty(store.GetSnapshot(42, 0).Cells);
        Assert.Equal(12f, previous.Totals.Seconds);
        Assert.Equal(0f, store.GetSummary(42, 0).Seconds);
    }

    [Fact]
    public void SharedColonyPeakIsIndependentOfWhichIndividualIsInspected()
    {
        var history = new FootprintsHistory();
        history.Record(1, 10, 2f, false, true);
        history.Record(2, 10, 8f, true, true);
        Snapshot colony = history.GetSnapshot(null, 0);

        Assert.Equal(2f, history.GetSnapshot(1, 0).PeakSeconds);
        Assert.Same(colony, history.GetSnapshot(null, 0));
        Assert.Equal(8f, history.GetSnapshot(2, 0).PeakSeconds);
        Assert.Same(colony, history.GetSnapshot(null, 0));
        Assert.Equal(10f, colony.PeakSeconds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleasesObsoleteSnapshotsWhenRecordingOrPruning(bool prune)
    {
        var store = new HistoryStore(new Dictionary<int, DuplicantFootprintHistory>(), _ => 0);
        store.Record(1, 10, 10, 5, 2f, true, true);
        WeakReference<Snapshot>[] snapshots = CacheSnapshots(store);

        if (prune)
            store.Prune(15, 5);
        else
            store.Record(1, 10, 10, 5, 1f, false, false);

        GC.Collect();
        Assert.All(snapshots, snapshot => Assert.False(snapshot.TryGetTarget(out _)));
        GC.KeepAlive(store);
    }

    [Fact]
    public void RemovingDuplicantDropsRecordsAndCachedSummariesWithoutAffectingSurvivors()
    {
        var saved = new Dictionary<int, DuplicantFootprintHistory>();
        var store = new HistoryStore(saved, _ => 0);
        store.Record(1, 10, 400, 5, 2f, true, true);
        store.Record(1, 11, 401, 5, 3f, false, true);
        store.Record(2, 12, 401, 5, 7f, true, true);
        store.GetSummary(1, 0);
        Snapshot colony = store.GetSnapshot(null, 0);
        Snapshot individual = store.GetSnapshot(1, 0);

        store.RemoveDuplicant(1);

        Assert.False(saved.ContainsKey(1));
        Assert.Equal(1, store.RecordCount);
        Assert.Equal(7f, store.GetSnapshot(null, 0).Totals.Seconds);
        Assert.Empty(store.GetSnapshot(1, 0).Cells);
        Assert.Equal(0f, store.GetSummary(1, 0).Seconds);
        Assert.Equal(12f, colony.Totals.Seconds);
        Assert.Equal(5f, individual.Totals.Seconds);
        long revision = store.Revision;
        store.RemoveDuplicant(1);
        Assert.Equal(revision, store.Revision);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void HistoryRemainsBoundedThrough450CyclesAndRepeatedDuplicantDeaths(int window)
    {
        var saved = new Dictionary<int, DuplicantFootprintHistory>();
        var store = new HistoryStore(saved, _ => 0);
        for (int cycle = 0; cycle < 450; cycle++)
        {
            store.Record(1, 10, cycle, window, 1f, false, true);
            int dyingDuplicant = cycle + 2;
            store.Record(dyingDuplicant, 11, cycle, window, 1f, false, true);
            store.RemoveDuplicant(dyingDuplicant);

            Assert.Single(saved);
            Assert.Equal(Math.Min(cycle + 1, window), store.RecordCount);
            Assert.Equal(Math.Min(cycle + 1, window), saved[1].Cycles.Count);
        }
        store.Prune(450 + window, window);
        Assert.Empty(saved);
        Assert.Equal(0, store.RecordCount);
        Assert.Empty(store.GetSnapshot(null, 0).Cells);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Snapshot>[] CacheSnapshots(HistoryStore store)
    {
        return new[]
        {
            new WeakReference<Snapshot>(store.GetSnapshot(null, 0)),
            new WeakReference<Snapshot>(store.GetSnapshot(1, 0))
        };
    }
}
