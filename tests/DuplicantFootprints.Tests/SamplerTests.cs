using System.Reflection;
using DuplicantFootprints;

public sealed class SamplerTests
{
    [Fact]
    public void DeathBeforeTheDeadTagIsAppliedDropsHistoryAndStopsRecording()
    {
        var history = new FootprintsHistory();
        history.TestSpawn();
        Sampler sampler = Spawn(42);
        try
        {
            history.Record(42, 10, 2f, true, true);
            int revision = Sampler.RosterRevision;

            sampler.Trigger((int)GameHashes.Died);
            sampler.Sim1000ms(1f);

            Assert.False(sampler.IsAlive);
            Assert.False(Sampler.Live.ContainsKey(42));
            Assert.NotEqual(revision, Sampler.RosterRevision);
            Assert.Equal(0, history.Store.RecordCount);
        }
        finally
        {
            sampler.TestCleanUp();
            history.TestCleanUp();
        }
    }

    [Fact]
    public void LoadedCorpseDropsHistoryEvenWhenTheHistoryComponentSpawnsLater()
    {
        FootprintsHistory.Reset();
        var sampler = new Sampler();
        sampler.Components[typeof(KPrefabID)] = new KPrefabID { InstanceID = 42, Dead = true };
        sampler.TestSpawn();
        var history = new FootprintsHistory();
        try
        {
            history.Record(42, 10, 2f, true, true);
            history.TestSpawn();
            sampler.Sim1000ms(1f);

            Assert.False(Sampler.Live.ContainsKey(42));
            Assert.Equal(0, history.Store.RecordCount);
        }
        finally
        {
            sampler.TestCleanUp();
            history.TestCleanUp();
        }
    }

    [Fact]
    public void CleanupUnregistersEvenWhenThePrefabComponentIsUnavailable()
    {
        Sampler sampler = Spawn(42);
        try
        {
            typeof(Sampler).GetField("prefabId", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(sampler, null);

            sampler.TestCleanUp();

            Assert.False(Sampler.Live.ContainsKey(42));
        }
        finally
        {
            sampler.TestCleanUp();
        }
    }

    [Fact]
    public void CleanupDoesNotUnregisterAReplacementSamplerWithTheSameId()
    {
        Sampler previous = Spawn(42);
        Sampler replacement = Spawn(42);
        try
        {
            previous.TestCleanUp();

            Assert.Same(replacement, Sampler.Live[42]);
        }
        finally
        {
            previous.TestCleanUp();
            replacement.TestCleanUp();
        }
    }

    private static Sampler Spawn(int id)
    {
        var sampler = new Sampler();
        sampler.Components[typeof(KPrefabID)] = new KPrefabID { InstanceID = id };
        sampler.TestSpawn();
        return sampler;
    }
}
