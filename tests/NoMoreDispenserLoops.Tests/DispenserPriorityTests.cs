using System.Reflection;
using HarmonyLib;
using NoMoreDispenserLoops;

public sealed class DispenserPriorityTests
{
    [Fact]
    public void SeparatePriorityOnlyChangesDispenserStorageFetches()
    {
        var db = Db.Get();
        db.ChoreTypes = new Database.ChoreTypes(null);
        db.ChoreGroups = new Database.ChoreGroups();
        db.ChoreTypes.StorageFetch.priority = 123;
        db.ChoreTypes.StorageFetch.explicitPriority = 456;
        db.ChoreTypes.StorageFetch.interruptPriority = 789;
        DispenserPriority.Register(db.ChoreTypes);
        var dispenser = new ObjectDispenser();
        var other = new ObjectDispenser();
        var otherChore = new ChoreType();

        try
        {
            DispenserOptions.SeparateDispenserPriority = false;
            Assert.Same(db.ChoreTypes.StorageFetch, DispenserPriority.Select(dispenser, db.ChoreTypes.StorageFetch));
            DispenserOptions.SeparateDispenserPriority = true;
            Assert.Same(DispenserPriority.ChoreType, DispenserPriority.Select(dispenser, db.ChoreTypes.StorageFetch));
            Assert.Same(db.ChoreTypes.StorageFetch, DispenserPriority.Select(new KMonoBehaviour(), db.ChoreTypes.StorageFetch));
            Assert.Same(otherChore, DispenserPriority.Select(other, otherChore));
            Assert.Contains(DispenserPriority.ChoreType, db.ChoreGroups.resources[0].choreTypes);
            Assert.Same(DispenserPriority.Group, db.ChoreGroups.resources[0]);
            Assert.Same(db.ChoreGroups.Storage, db.ChoreGroups.resources[1]);
            Assert.Equal(123, DispenserPriority.ChoreType.priority);
            Assert.Equal(456, DispenserPriority.ChoreType.explicitPriority);
            Assert.Equal(789, DispenserPriority.ChoreType.interruptPriority);
        }
        finally
        {
            DispenserOptions.SeparateDispenserPriority = false;
            DispenserPriority.ChoreType = null;
            DispenserPriority.Group = null;
        }
    }

    [Theory]
    [InlineData(typeof(RegisterDispenserPriorityPatch))]
    [InlineData(typeof(DispenserFilteredStoragePriorityPatch))]
    public void ConstructorPatchesIdentifyExistingParameterizedConstructors(Type patchType)
    {
        HarmonyPatch patch = patchType.GetCustomAttribute<HarmonyPatch>();
        Assert.NotNull(patch.ArgumentTypes);
        Assert.NotEmpty(patch.ArgumentTypes);
        Assert.NotNull(patch.TargetType.GetConstructor(patch.ArgumentTypes));
    }

    [Fact]
    public void StorageTraitRestrictionsAppearInDispenserPriorityDisplay()
    {
        var storage = Db.Get().ChoreGroups.Storage;
        DispenserPriority.Group = new ChoreGroup("Dispensing", "Dispensing", null, "", 1);
        var trait = new Klei.AI.Trait();
        var traits = new Klei.AI.Traits { StorageDisablingTrait = trait };
        try
        {
            Klei.AI.Trait disablingTrait = null;
            bool disabled = false;
            DispenserTraitDisplayPatch.Postfix(traits, DispenserPriority.Group, ref disablingTrait, ref disabled);
            Assert.True(disabled);
            Assert.Same(trait, disablingTrait);

            disabled = false;
            disablingTrait = null;
            DispenserTraitDisplayPatch.Postfix(traits, storage, ref disablingTrait, ref disabled);
            Assert.False(disabled);
            Assert.Null(disablingTrait);

            traits.StorageDisablingTrait = null;
            DispenserTraitDisplayPatch.Postfix(traits, DispenserPriority.Group, ref disablingTrait, ref disabled);
            Assert.False(disabled);
            Assert.Null(disablingTrait);
        }
        finally
        {
            DispenserPriority.Group = null;
        }
    }

    [Fact]
    public void PickupRestrictionsUseTheOriginalStorageFetchType()
    {
        var original = Db.Get().ChoreTypes.StorageFetch;
        DispenserPriority.ChoreType = new ChoreType();
        try
        {
            ChoreType type = DispenserPriority.ChoreType;
            DispenserPickupPermissionPatch.Prefix(ref type);
            Assert.Same(original, type);

            type = new ChoreType();
            var other = type;
            DispenserPickupPermissionPatch.Prefix(ref type);
            Assert.Same(other, type);
        }
        finally
        {
            DispenserPriority.ChoreType = null;
        }
    }

    [Fact]
    public void StorageTraitRestrictionsStillApplyToDispenserErrands()
    {
        DispenserPriority.ChoreType = new ChoreType();
        try
        {
            var consumer = new ChoreConsumer { TraitsAllowStorage = false };
            bool permitted = true;
            DispenserTraitPermissionPatch.Postfix(consumer, DispenserPriority.ChoreType, ref permitted);
            Assert.False(permitted);

            permitted = true;
            DispenserTraitPermissionPatch.Postfix(consumer, new ChoreType(), ref permitted);
            Assert.True(permitted);

            consumer.TraitsAllowStorage = true;
            permitted = false;
            DispenserTraitPermissionPatch.Postfix(consumer, DispenserPriority.ChoreType, ref permitted);
            Assert.False(permitted);
        }
        finally
        {
            DispenserPriority.ChoreType = null;
        }
    }
}
