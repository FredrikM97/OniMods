using System.Reflection;
using DuplicantFootprints;

public sealed class SamplerTests
{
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
