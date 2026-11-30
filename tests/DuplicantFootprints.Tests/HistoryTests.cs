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
