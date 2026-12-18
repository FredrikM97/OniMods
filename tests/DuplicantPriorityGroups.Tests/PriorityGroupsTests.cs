using DuplicantPriorityGroups;
using System.Reflection;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

public sealed class PriorityGroupsTests : IDisposable
{
    private readonly PriorityGroupsData data = new();
    private readonly ChoreGroup build = new() { Id = "Build" };
    private readonly ChoreGroup clean = new() { Id = "Clean" };

    public PriorityGroupsTests()
    {
        Db.Get().ChoreGroups.resources.AddRange(new[] { build, clean });
        SaveGame.Instance = new SaveGame();
        SaveGame.Instance.Attached[typeof(PriorityGroupsData)] = data;
    }

    public void Dispose()
    {
        Db.Get().ChoreGroups.resources.Clear();
        Components.LiveMinionIdentities.Items.Clear();
        Components.MinionAssignablesProxy.Items.Clear();
        Immigration.Instance = new Immigration();
        SaveGame.Instance = null;
    }

    [Fact]
    public void JoiningAppliesPresetAndSingleChoreEditPreservesOtherOverrides()
    {
        PriorityGroup builders = data.State.Create("Builders",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 2 });
        var (minion, consumer, _) = Minion(1);
        var (_, unrelated, _) = Minion(2);
        data.Assign(minion, builders.Id);
        Assert.Equal(5, consumer.Priorities["Build"]);
        Assert.Equal(2, consumer.Priorities["Clean"]);
        consumer.SetPersonalPriority(clean, 4);

        data.SetPriority(builders.Id, build, 1);

        Assert.Equal(1, consumer.Priorities["Build"]);
        Assert.Equal(4, consumer.Priorities["Clean"]);
        Assert.Empty(unrelated.Priorities);
    }

    [Fact]
    public void ReassigningToCurrentGroupDoesNotResetPersonalOverrides()
    {
        PriorityGroup builders = data.State.Create("Builders",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 2 });
        var (minion, consumer, _) = Minion(1);
        data.Assign(minion, builders.Id);
        consumer.SetPersonalPriority(clean, 4);

        data.Assign(minion, builders.Id);

        Assert.Equal(5, consumer.Priorities["Build"]);
        Assert.Equal(4, consumer.Priorities["Clean"]);
    }

    [Fact]
    public void DefaultGroupUsesGameDefaultsWithoutResettingExistingDuplicants()
    {
        var (minion, consumer, _) = Minion(1);
        consumer.SetPersonalPriority(build, 5);
        data.Spawn();
        Assert.Equal(PriorityGroupState.DefaultId, data.State.GroupFor(1));
        Assert.Equal(5, consumer.Priorities["Build"]);

        data.SetPriority(PriorityGroupState.DefaultId, clean, 4);
        Assert.Equal(4, Immigration.Instance.GetPersonalPriority(clean));
        Assert.Equal(4, consumer.Priorities["Clean"]);
        Assert.Equal(5, consumer.Priorities["Build"]);
        data.Assign(minion, PriorityGroupState.DefaultId);
        Assert.Equal(5, consumer.Priorities["Build"]);
    }

    [Fact]
    public void StoredMembersReceiveOnlyQueuedChangesAfterSaveAndRestore()
    {
        var (minion, consumer, proxy) = Minion(7);
        PriorityGroup group = data.State.Create("Builders", new Dictionary<string, int> { ["Build"] = 5 });
        data.Assign(minion, group.Id);
        consumer.SetPersonalPriority(clean, 1);
        proxy.target = null;
        Components.LiveMinionIdentities.Items.Remove(minion);

        data.SetPriority(group.Id, build, 2);
        group.Collapsed = true;
        PriorityGroupsData loaded = Reload(data);
        PriorityGroupState restored = loaded.State;
        Assert.Equal(group.Id, restored.GroupFor(7));
        Assert.True(restored.Get(group.Id).Collapsed);
        Assert.Equal(2, restored.Members[7].Pending["Build"]);
        Assert.Single(restored.Members[7].Pending);

        proxy.target = minion;
        loaded.ApplyPending(minion);
        Assert.Equal(2, consumer.Priorities["Build"]);
        Assert.Equal(1, consumer.Priorities["Clean"]);
        Assert.Empty(loaded.State.Members[7].Pending);
        consumer.SetPersonalPriority(build, 4);
        loaded.ApplyPending(minion);
        Assert.Equal(4, consumer.Priorities["Build"]);
    }

    [Fact]
    public void MovingBackToDefaultKeepsCurrentPrioritiesAndSurvivesLoading()
    {
        var (minion, consumer, _) = Minion(1);
        PriorityGroup group = data.State.Create("Builders",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 1 });
        data.Assign(minion, group.Id);
        consumer.SetPersonalPriority(clean, 3);
        Immigration.Instance.SetPersonalPriority(build, 2);
        Immigration.Instance.SetPersonalPriority(clean, 4);

        data.Assign(minion, PriorityGroupState.DefaultId);
        Assert.Equal(5, consumer.Priorities["Build"]);
        Assert.Equal(3, consumer.Priorities["Clean"]);
        Assert.Empty(data.State.Members[1].Pending);
        consumer.SetPersonalPriority(build, 1);
        PriorityGroupsData loaded = Reload(data);

        Assert.Equal(PriorityGroupState.DefaultId, loaded.State.GroupFor(1));
        Assert.Equal(1, consumer.Priorities["Build"]);
        Assert.Empty(loaded.State.Members[1].Pending);
    }

    [Fact]
    public void GroupNamesAreUniquePerPlanetButDefaultsNameIsUniqueEverywhere()
    {
        var state = new PriorityGroupState();
        PriorityGroup terraMiners = state.Create("Miners", new Dictionary<string, int>(), 1);
        PriorityGroup moonMiners = state.Create(" miners ", new Dictionary<string, int>(), 2);

        Assert.Equal("miners", moonMiners.Name);
        Assert.Throws<ArgumentException>(() => state.Create("MINERS", new Dictionary<string, int>(), 1));
        Assert.Throws<ArgumentException>(() => state.Create("Default", new Dictionary<string, int>(), 2));
        Assert.Throws<ArgumentException>(() => state.Rename(PriorityGroupState.DefaultId, "Miners"));
        state.Rename(terraMiners.Id, "Miners");
        state.Create("Farmers", new Dictionary<string, int>(), 1);
        Assert.Throws<ArgumentException>(() => state.Rename(terraMiners.Id, "farmers"));
        state.Rename(moonMiners.Id, "Farmers");

        PriorityGroupState restored = PriorityGroupState.Deserialize(state.Serialize());
        Assert.Equal(new[] { PriorityGroupState.NoWorld, 1, 2, 1 }, restored.Groups.Select(group => group.WorldId));
    }

    [Fact]
    public void DisabledChoresStayDisabledAndDeletingGroupPreservesCurrentPriorities()
    {
        var (minion, consumer, _) = Minion(1);
        consumer.Disabled.Add(build.Id);
        PriorityGroup group = data.State.Create("Cleaners",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 4 });
        data.Assign(minion, group.Id);
        Assert.False(consumer.Priorities.ContainsKey("Build"));
        Assert.Equal(4, consumer.Priorities["Clean"]);

        data.State.Delete(group.Id);
        Assert.Equal(PriorityGroupState.DefaultId, data.State.GroupFor(1));
        Assert.Equal(4, consumer.Priorities["Clean"]);
        Assert.Throws<InvalidOperationException>(() => data.State.Delete(PriorityGroupState.DefaultId));
    }

    [Fact]
    public void RoundTripDoesNotDuplicateDefaultAndRejectsBrokenMembership()
    {
        var state = new PriorityGroupState();
        state.Create("Builders", new Dictionary<string, int>());
        PriorityGroupState restored = PriorityGroupState.Deserialize(state.Serialize());
        Assert.Equal(2, restored.Groups.Count);
        Assert.Throws<ArgumentException>(() => restored.Create(" builders ", new Dictionary<string, int>()));
        Assert.Throws<ArgumentException>(() => restored.Rename(PriorityGroupState.DefaultId, "<b>Name"));
        restored.Members[1] = new PriorityGroupMember { GroupId = "missing" };
        Assert.Throws<InvalidOperationException>(() => PriorityGroupState.Deserialize(restored.Serialize()));
    }

    [Fact]
    public void ReassignmentReplacesPendingPresetInsteadOfKeepingOldGroupChanges()
    {
        var state = new PriorityGroupState();
        PriorityGroup builders = state.Create("Builders",
            new Dictionary<string, int> { ["Build"] = 5, ["Clean"] = 1 });
        PriorityGroup cleaners = state.Create("Cleaners",
            new Dictionary<string, int> { ["Build"] = 2, ["Clean"] = 5 });
        state.Assign(1, builders.Id, builders.Priorities);
        state.QueuePriority(1, "Build", 4);

        state.Assign(1, cleaners.Id, cleaners.Priorities);

        Assert.Equal(cleaners.Id, state.GroupFor(1));
        Assert.Equal(2, state.Members[1].Pending["Build"]);
        Assert.Equal(5, state.Members[1].Pending["Clean"]);
        state.Delete(cleaners.Id);
        Assert.Empty(state.Members[1].Pending);
    }

    private static PriorityGroupsData Reload(PriorityGroupsData source)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(PriorityGroupsData).GetMethod("OnSerialize", flags).Invoke(source, null);
        FieldInfo saved = typeof(PriorityGroupsData).GetField("savedGroups", flags);
        var loaded = new PriorityGroupsData();
        saved.SetValue(loaded, saved.GetValue(source));
        SaveGame.Instance.Attached[typeof(PriorityGroupsData)] = loaded;
        loaded.Spawn();
        return loaded;
    }

    private static (MinionIdentity, ChoreConsumer, MinionAssignablesProxy) Minion(int id)
    {
        var prefab = new KPrefabID { InstanceID = id };
        var owner = new Ownables();
        owner.Attached[typeof(KPrefabID)] = prefab;
        var minion = new MinionIdentity { Owner = owner };
        var consumer = new ChoreConsumer();
        minion.Attached[typeof(ChoreConsumer)] = consumer;
        var proxy = new MinionAssignablesProxy { target = minion };
        proxy.Attached[typeof(KPrefabID)] = prefab;
        Components.MinionAssignablesProxy.Items.Add(proxy);
        Components.LiveMinionIdentities.Items.Add(minion);
        return (minion, consumer, proxy);
    }
}
