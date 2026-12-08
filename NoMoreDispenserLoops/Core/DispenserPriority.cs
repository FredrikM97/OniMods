using System;
using HarmonyLib;
using Klei.AI;
using NoMoreDispenserLoops;

internal static class DispenserPriority
{
    private const string GroupId = "NoMoreDispenserLoopsDispensing";
    private const string ChoreId = "NoMoreDispenserLoopsDispenseFetch";
    internal static ChoreGroup Group;
    internal static ChoreType ChoreType;

    internal static void Register(Database.ChoreTypes choreTypes)
    {
        ChoreType storageFetch = choreTypes.StorageFetch;
        ChoreGroup storageGroup = Db.Get().ChoreGroups.Storage;
        Strings.Add("STRINGS.DUPLICANTS.CHOREGROUPS.NOMOREDISPENSERLOOPSDISPENSING.DESC",
            "Deliver materials to Automatic Dispensers.");
        Group = new ChoreGroup(GroupId, "Dispensing", storageGroup.attribute,
            storageGroup.sprite, storageGroup.DefaultPersonalPriority);
        var groups = Db.Get().ChoreGroups.resources;
        groups.Insert(groups.IndexOf(storageGroup), Group);
        ChoreType = new ChoreType(ChoreId, choreTypes, new[] { GroupId }, "",
            STRINGS.DUPLICANTS.CHORES.STORAGEFETCH.NAME,
            STRINGS.DUPLICANTS.CHORES.STORAGEFETCH.STATUS,
            STRINGS.DUPLICANTS.CHORES.STORAGEFETCH.TOOLTIP,
            storageFetch.interruptExclusion, storageFetch.priority, storageFetch.explicitPriority)
        {
            interruptPriority = storageFetch.interruptPriority,
            reportName = storageFetch.reportName
        };
    }

    internal static ChoreType Select(KMonoBehaviour root, ChoreType original)
    {
        return DispenserOptions.SeparateDispenserPriority && root is ObjectDispenser &&
            original == Db.Get().ChoreTypes.StorageFetch
            ? ChoreType ?? throw new InvalidOperationException("No More Dispenser Loops: dispenser chore type is not registered.")
            : original;
    }
}

[HarmonyPatch(typeof(Database.ChoreTypes), MethodType.Constructor, new Type[] { typeof(ResourceSet) })]
internal static class RegisterDispenserPriorityPatch
{
    private static void Postfix(Database.ChoreTypes __instance)
    {
        if (DispenserOptions.SeparateDispenserPriority)
            DispenserPriority.Register(__instance);
    }
}

[HarmonyPatch(typeof(FilteredStorage), MethodType.Constructor,
    new Type[] { typeof(KMonoBehaviour), typeof(Tag[]), typeof(IUserControlledCapacity), typeof(bool), typeof(ChoreType) })]
internal static class DispenserFilteredStoragePriorityPatch
{
    internal static void Prefix(KMonoBehaviour root, ref ChoreType fetch_chore_type)
    {
        fetch_chore_type = DispenserPriority.Select(root, fetch_chore_type);
    }
}

[HarmonyPatch(typeof(Pickupable), nameof(Pickupable.isChoreAllowedToPickup))]
internal static class DispenserPickupPermissionPatch
{
    internal static void Prefix(ref ChoreType choreType)
    {
        if (DispenserPriority.ChoreType != null && choreType == DispenserPriority.ChoreType)
            choreType = Db.Get().ChoreTypes.StorageFetch;
    }
}

[HarmonyPatch(typeof(Traits), nameof(Traits.IsChoreGroupDisabled),
    new Type[] { typeof(ChoreGroup), typeof(Trait) },
    new ArgumentType[] { ArgumentType.Normal, ArgumentType.Out })]
internal static class DispenserTraitDisplayPatch
{
    internal static void Postfix(Traits __instance, ChoreGroup choreGroup,
        ref Trait disablingTrait, ref bool __result)
    {
        if (!__result && DispenserPriority.Group != null && choreGroup == DispenserPriority.Group)
            __result = __instance.IsChoreGroupDisabled(Db.Get().ChoreGroups.Storage, out disablingTrait);
    }
}

[HarmonyPatch(typeof(ChoreConsumer), nameof(ChoreConsumer.IsPermittedOrEnabled))]
internal static class DispenserTraitPermissionPatch
{
    internal static void Postfix(ChoreConsumer __instance, ChoreType chore_type, ref bool __result)
    {
        if (__result && DispenserPriority.ChoreType != null && chore_type == DispenserPriority.ChoreType)
            __result = __instance.IsPermittedByTraits(Db.Get().ChoreGroups.Storage);
    }
}
