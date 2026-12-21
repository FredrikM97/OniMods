using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

internal static class DispenserFetchFilter
{
    [ThreadStatic]
    private static bool[] exclusionScratch;
    private static readonly AccessTools.FieldRef<FetchManager, List<FetchManager.Pickup>> Pickups =
        AccessTools.FieldRefAccess<FetchManager, List<FetchManager.Pickup>>("pickups");
    private static readonly AccessTools.FieldRef<FetchManager.FetchablesByPrefabId, List<FetchManager.Pickup>> EligiblePickups =
        AccessTools.FieldRefAccess<FetchManager.FetchablesByPrefabId, List<FetchManager.Pickup>>("pickupsWhichCanBePickedUp");
    private static readonly AccessTools.FieldRef<FetchManager.FetchablesByPrefabId, Dictionary<int, int>> CellCosts =
        AccessTools.FieldRefAccess<FetchManager.FetchablesByPrefabId, Dictionary<int, int>>("cellCosts");

    internal static bool IsExcluded(Pickupable pickup, Storage destination)
    {
        NoMoreDispenserLoopsComponent dispenser;
        if (!DropTileRegistry.TryGetDispenser(destination, out dispenser) || pickup == null)
            return false;
        Storage source = pickup.storage;
        int cell = pickup.cachedCell;
        if (source == null && !DropTileRegistry.IsCellExcluded(cell))
            return false;
        if (source != null)
            return dispenser.DebrisOnly || source.masterPriority >= destination.masterPriority;

        IReadOnlyList<NoMoreDispenserLoopsComponent> owners;
        if (!DropTileRegistry.TryGetCellOwners(cell, out owners))
            return true;

        int destinationId = 0;
        PrioritySetting destinationPriority = default(PrioritySetting);
        bool priorityChecked = false;
        Tag prefabTag = pickup.KPrefabID.PrefabTag;
        for (int i = 0; i < owners.Count; i++)
        {
            NoMoreDispenserLoopsComponent owner = owners[i];
            if (!owner.FilterContainsPrefabTag(prefabTag))
                continue;
            if (!DropTileRegistry.HasPriorityExceptions || !owner.AllowHigherPriority)
                return true;
            if (!priorityChecked)
            {
                destinationId = destination.GetInstanceID();
                if (!DropTileRegistry.TryGetPriority(destination, out destinationPriority))
                    return true;
                priorityChecked = true;
            }
            if (destinationId == owner.StorageId || destinationPriority <= owner.Priority)
                return true;
        }
        return false;
    }

    internal static bool CanShareDelivery(FetchChore root, FetchChore other)
    {
        // Keep this in sync with FetchAreaChore.StatesInstance.Begin.
        return other != null && other != root && other.overrideTarget == null && other.driver == null &&
            other.tagsHash == root.tagsHash && other.requiredTag == root.requiredTag &&
            other.forbidHash == root.forbidHash;
    }

    internal static bool FilterDeliveries(FetchChore root, Pickupable pickup,
        List<Chore.Precondition.Context> contexts)
    {
        bool rootIsDispenser = pickup == null && DropTileRegistry.IsDispenser(root.destination);
        bool separatePriorities = pickup == null && rootIsDispenser && DropTileRegistry.HasPriorityExceptions;
        PrioritySetting rootPriority = default(PrioritySetting);
        bool hasRootPriority = !separatePriorities || DropTileRegistry.TryGetPriority(root.destination, out rootPriority);
        bool hasFilteredDelivery = false;
        int retained = 0;
        for (int i = 0; i < contexts.Count; i++)
        {
            Chore.Precondition.Context context = contexts[i];
            FetchChore chore = context.chore as FetchChore;
            if (CanShareDelivery(root, chore))
            {
                bool isDispenser = DropTileRegistry.IsDispenser(chore.destination);
                PrioritySetting priority;
                bool remove = pickup != null
                    ? IsExcluded(pickup, chore.destination)
                    : isDispenser != rootIsDispenser ||
                        (separatePriorities && (!hasRootPriority ||
                            !DropTileRegistry.TryGetPriority(chore.destination, out priority) || priority != rootPriority));
                if (remove)
                    continue;
                hasFilteredDelivery |= isDispenser;
            }
            if (retained != i)
                contexts[retained] = context;
            retained++;
        }
        if (retained < contexts.Count)
            contexts.RemoveRange(retained, contexts.Count - retained);
        return hasFilteredDelivery;
    }

    private static bool IsBetter(FetchManager.Pickup candidate, FetchManager.Pickup current)
    {
        if (candidate.PathCost != current.PathCost)
            return candidate.PathCost < current.PathCost;
        if (candidate.foodQuality != current.foodQuality)
            return candidate.foodQuality > current.foodQuality;
        return candidate.freshness > current.freshness;
    }

    // Vanilla sorts representatives by tag hash, then descending priority.
    private static int FindRepresentative(List<FetchManager.Pickup> representatives, FetchManager.Pickup candidate)
    {
        int low = 0;
        int high = representatives.Count - 1;
        while (low <= high)
        {
            int middle = low + (high - low) / 2;
            FetchManager.Pickup representative = representatives[middle];
            if (representative.tagBitsHash < candidate.tagBitsHash ||
                (representative.tagBitsHash == candidate.tagBitsHash &&
                 representative.masterPriority > candidate.masterPriority))
                low = middle + 1;
            else if (representative.tagBitsHash > candidate.tagBitsHash ||
                representative.masterPriority < candidate.masterPriority)
                high = middle - 1;
            else
                return middle;
        }
        return -1;
    }

    private static void FindAlternativeForRepresentative(FetchManager.FetchablesByPrefabId group,
        FetchManager.Pickup representative, Storage destination, FetchChore chore,
        ref FetchManager.Pickup best, ref bool found)
    {
        Dictionary<int, int> costs = CellCosts(group);
        foreach (FetchManager.Pickup candidate in EligiblePickups(group))
        {
            if (candidate.tagBitsHash != representative.tagBitsHash ||
                candidate.masterPriority != representative.masterPriority)
                continue;

            int cost;
            if (!costs.TryGetValue(candidate.pickupable.cachedCell, out cost) || cost < 0)
                continue;

            FetchManager.Pickup reachable = candidate;
            reachable.PathCost = (ushort)cost;
            if ((!found || IsBetter(reachable, best)) &&
                !IsExcluded(reachable.pickupable, destination) &&
                FetchManager.IsFetchablePickup(reachable.pickupable, chore, destination))
            {
                best = reachable;
                found = true;
            }
        }
    }

    internal static Pickupable FindTarget(FetchManager manager, Storage destination, FetchChore chore)
    {
        bool found = false;
        bool sawExcluded = false;
        FetchManager.Pickup best = default(FetchManager.Pickup);

        foreach (FetchManager.Pickup pickup in Pickups(manager))
        {
            if (IsExcluded(pickup.pickupable, destination))
            {
                sawExcluded = true;
                continue;
            }
            if (FetchManager.IsFetchablePickup(pickup.pickupable, chore, destination))
            {
                if (!sawExcluded)
                    return pickup.pickupable;
                best = pickup;
                found = true;
                break;
            }
        }

        // Without an excluded representative, the mod has not hidden an alternative.
        return sawExcluded ? FindAlternatives(manager, destination, chore, best, found) : null;
    }

    private static Pickupable FindAlternatives(FetchManager manager, Storage destination, FetchChore chore,
        FetchManager.Pickup best, bool found)
    {
        bool[] excluded = exclusionScratch;
        exclusionScratch = null;
        try
        {
            if (chore.criteria == FetchChore.MatchCriteria.MatchID && chore.tags.Count <= 1)
            {
                foreach (Tag tag in chore.tags)
                {
                    if (manager.prefabIdToFetchables.TryGetValue(tag, out FetchManager.FetchablesByPrefabId group))
                        FindAlternatives(group, destination, chore, ref best, ref found, ref excluded);
                }
            }
            else
            {
                // Keep registry order for multi-material searches so equal-ranked choices stay unchanged.
                foreach (var entry in manager.prefabIdToFetchables)
                {
                    if (chore.criteria == FetchChore.MatchCriteria.MatchID && !chore.tags.Contains(entry.Key))
                        continue;
                    FindAlternatives(entry.Value, destination, chore, ref best, ref found, ref excluded);
                }
            }
            return found ? best.pickupable : null;
        }
        finally
        {
            exclusionScratch = excluded;
        }
    }

    private static void FindAlternatives(FetchManager.FetchablesByPrefabId group, Storage destination,
        FetchChore chore, ref FetchManager.Pickup best, ref bool found, ref bool[] excluded)
    {
        List<FetchManager.Pickup> representatives = group.finalPickups;
        if (excluded == null || excluded.Length < representatives.Count)
            excluded = new bool[representatives.Count];
        int excludedRepresentative = -1;
        bool multipleExcludedRepresentatives = false;
        for (int i = 0; i < representatives.Count; i++)
        {
            excluded[i] = IsExcluded(representatives[i].pickupable, destination);
            if (!excluded[i])
                continue;
            if (excludedRepresentative >= 0)
                multipleExcludedRepresentatives = true;
            excludedRepresentative = i;
        }
        if (excludedRepresentative < 0)
            return;
        if (!multipleExcludedRepresentatives)
        {
            FindAlternativeForRepresentative(group, representatives[excludedRepresentative],
                destination, chore, ref best, ref found);
            return;
        }

        bool hasAlternative = false;
        FetchManager.Pickup alternative = default(FetchManager.Pickup);
        int alternativeRepresentative = int.MaxValue;
        Dictionary<int, int> costs = CellCosts(group);
        foreach (FetchManager.Pickup candidate in EligiblePickups(group))
        {
            int cost;
            if (!costs.TryGetValue(candidate.pickupable.cachedCell, out cost) || cost < 0)
                continue;

            FetchManager.Pickup reachable = candidate;
            reachable.PathCost = (ushort)cost;
            if (found && !IsBetter(reachable, best))
                continue;

            int representativeIndex = FindRepresentative(representatives, candidate);
            if (representativeIndex < 0 || !excluded[representativeIndex])
                continue;
            if (hasAlternative && !IsBetter(reachable, alternative) &&
                (representativeIndex >= alternativeRepresentative || IsBetter(alternative, reachable)))
                continue;
            if (IsExcluded(reachable.pickupable, destination))
                continue;
            if (FetchManager.IsFetchablePickup(reachable.pickupable, chore, destination))
            {
                alternative = reachable;
                alternativeRepresentative = representativeIndex;
                hasAlternative = true;
            }
        }
        if (hasAlternative)
        {
            best = alternative;
            found = true;
        }
    }
}

[HarmonyPatch(typeof(FetchChore), nameof(FetchChore.FindFetchTarget))]
internal static class DispenserFindFetchTargetPatch
{
    internal static bool Prefix(FetchChore __instance, ChoreConsumerState consumer_state, ref Pickupable __result)
    {
        // Auto-Sweepers must search their own reachable pickups, not a duplicant's cached list.
        if (consumer_state != null && consumer_state.hasSolidTransferArm)
            return true;

        NoMoreDispenserLoopsComponent dispenser;
        if (!DropTileRegistry.TryGetDispenser(__instance.destination, out dispenser) ||
            (!DropTileRegistry.HasExcludedCells && !dispenser.DebrisOnly))
            return true;

        __result = DispenserFetchFilter.FindTarget(Game.Instance.fetchManager, __instance.destination, __instance);
        return false;
    }
}

[HarmonyPatch]
internal static class DispenserFetchPreconditionPatch
{
    private static MethodBase TargetMethod()
    {
        return FetchChore.IsFetchTargetAvailable.fn.Method;
    }

    internal static void Prefix(ref Chore.Precondition.Context context)
    {
        FetchChore chore = context.chore as FetchChore;
        if (chore != null &&
            DispenserFetchFilter.IsExcluded(context.data as Pickupable, chore.destination))
            context.data = null;
    }
}

[HarmonyPatch(typeof(FetchManager), nameof(FetchManager.IsFetchablePickup))]
internal static class DispenserFetchablePickupPatch
{
    internal static bool Prefix(Pickupable pickup, FetchChore chore, Storage destination, ref bool __result)
    {
        if (!DispenserFetchFilter.IsExcluded(pickup, destination))
            return true;

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(FetchAreaChore), nameof(FetchAreaChore.GatherNearbyFetchChores))]
internal static class SeparateDispenserDeliveriesPatch
{
    internal static void Postfix(FetchChore root_chore, Chore.Precondition.Context context,
        List<Chore.Precondition.Context> succeeded_contexts)
    {
        if (!DropTileRegistry.HasDispensers)
            return;

        bool hasFilteredDelivery = DispenserFetchFilter.FilterDeliveries(
            root_chore, context.data as Pickupable, succeeded_contexts);
        if (DispenserFetchAreaScopePatch.Active)
            DispenserFetchAreaScopePatch.Destinations = hasFilteredDelivery ? succeeded_contexts : null;
    }
}

[HarmonyPatch(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.Begin))]
internal static class DispenserFetchAreaScopePatch
{
    [ThreadStatic]
    internal static bool Active;
    [ThreadStatic]
    internal static Storage Destination;
    [ThreadStatic]
    internal static FetchChore RootChore;
    [ThreadStatic]
    internal static List<Chore.Precondition.Context> Destinations;

    internal struct ScopeState
    {
        internal bool Active;
        internal Storage Destination;
        internal FetchChore RootChore;
        internal List<Chore.Precondition.Context> Destinations;
    }

    internal static void Prefix(FetchChore ___rootChore, Chore.Precondition.Context context, out ScopeState __state)
    {
        __state = new ScopeState { Active = Active, Destination = Destination, RootChore = RootChore, Destinations = Destinations };
        Active = DropTileRegistry.HasDispensers;
        Destination = Active && DropTileRegistry.IsDispenser(___rootChore.destination)
            ? ___rootChore.destination : null;
        RootChore = Active ? ___rootChore : null;
        Destinations = null;
    }

    internal static Exception Finalizer(Exception __exception, ScopeState __state)
    {
        Active = __state.Active;
        Destination = __state.Destination;
        RootChore = __state.RootChore;
        Destinations = __state.Destinations;
        return __exception;
    }
}

[HarmonyPatch]
internal static class DispenserFetchAreaPickupPatch
{
    private static MethodBase TargetMethod()
    {
        MethodInfo target = null;
        foreach (Type nested in typeof(FetchAreaChore.StatesInstance).GetNestedTypes(BindingFlags.NonPublic))
        {
            foreach (MethodInfo method in nested.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (!method.Name.StartsWith("<Begin>b__", StringComparison.Ordinal) ||
                    method.ReturnType != typeof(Util.IterationInstruction) ||
                    parameters.Length != 2 || parameters[0].ParameterType != typeof(object) ||
                    parameters[1].ParameterType != typeof(object))
                    continue;

                if (target != null)
                    throw new InvalidOperationException("No More Dispenser Loops: multiple fetch-area pickup visitors found.");
                target = method;
            }
        }
        return target ?? throw new MissingMethodException("No More Dispenser Loops: fetch-area pickup visitor not found.");
    }

    internal static bool Prefix(object obj, ref Util.IterationInstruction __result)
    {
        if (!DispenserFetchAreaScopePatch.Active)
            return true;
        Storage destination = DispenserFetchAreaScopePatch.Destination;
        if (DispenserFetchFilter.IsExcluded(obj as Pickupable, destination))
        {
            __result = Util.IterationInstruction.Continue;
            return false;
        }
        return true;
    }

    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        MethodInfo add = typeof(List<Pickupable>).GetMethod(nameof(List<Pickupable>.Add));
        MethodInfo storage = typeof(Pickupable).GetProperty(nameof(Pickupable.storage)).GetGetMethod();
        MethodInfo isNull = typeof(Util).GetMethod(nameof(Util.IsNullOrDestroyed), new[] { typeof(object) });
        int addIndex = -1;
        int storageIndex = -1;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Callvirt)
                continue;
            if (Equals(code[i].operand, add))
            {
                if (addIndex >= 0)
                    throw new InvalidOperationException("No More Dispenser Loops: multiple fetch-area pickup additions found.");
                addIndex = i;
            }
            else if (Equals(code[i].operand, storage))
            {
                if (storageIndex >= 0)
                    throw new InvalidOperationException("No More Dispenser Loops: multiple fetch-area storage checks found.");
                storageIndex = i;
            }
        }
        if (storageIndex < 1 || storageIndex + 2 >= code.Count || addIndex <= storageIndex + 2 ||
            code[storageIndex - 1].opcode != OpCodes.Ldloc_0 ||
            code[storageIndex + 1].opcode != OpCodes.Call || !Equals(code[storageIndex + 1].operand, isNull) ||
            (code[storageIndex + 2].opcode != OpCodes.Brtrue && code[storageIndex + 2].opcode != OpCodes.Brtrue_S) ||
            code[storageIndex].blocks.Count != 0 || code[addIndex].blocks.Count != 0)
            throw new InvalidOperationException("No More Dispenser Loops: unsupported fetch-area pickup visitor.");

        // The visitor has accepted this pickup, but Begin has not assigned deliveries yet.
        var duplicate = new CodeInstruction(OpCodes.Dup);
        code[addIndex].MoveLabelsTo(duplicate);
        code.Insert(addIndex, duplicate);
        code.Insert(addIndex + 1, new CodeInstruction(OpCodes.Call,
            typeof(DispenserFetchAreaPickupPatch).GetMethod(nameof(FilterDeliveries), BindingFlags.Static | BindingFlags.NonPublic)));
        var storedPickup = new CodeInstruction(OpCodes.Dup);
        code[storageIndex].MoveLabelsTo(storedPickup);
        code.Insert(storageIndex, storedPickup);
        code.Insert(storageIndex + 1, new CodeInstruction(OpCodes.Call,
            typeof(DispenserFetchAreaPickupPatch).GetMethod(nameof(PrepareStoredPickup), BindingFlags.Static | BindingFlags.NonPublic)));
        return code;
    }

    internal static void PrepareStoredPickup(Pickupable pickup)
    {
        List<Chore.Precondition.Context> contexts = DispenserFetchAreaScopePatch.Destinations;
        FetchChore root = DispenserFetchAreaScopePatch.RootChore;
        if (!DispenserFetchAreaScopePatch.Active || contexts == null || pickup.storage == null ||
            DispenserFetchFilter.IsExcluded(pickup, root.destination))
            return;

        bool excludedDelivery = false;
        foreach (Chore.Precondition.Context context in contexts)
        {
            FetchChore chore = context.chore as FetchChore;
            if (chore == null)
                return;
            if (DispenserFetchFilter.CanShareDelivery(root, chore) &&
                DispenserFetchFilter.IsExcluded(pickup, chore.destination))
            {
                excludedDelivery = true;
                break;
            }
        }
        if (!excludedDelivery)
            return;

        // Do not change the batch if vanilla would reject this pickup for another delivery.
        foreach (Chore.Precondition.Context context in contexts)
        {
            FetchChore chore = context.chore as FetchChore;
            if (chore == null)
                return;
            if ((!DispenserFetchFilter.CanShareDelivery(root, chore) ||
                !DispenserFetchFilter.IsExcluded(pickup, chore.destination)) &&
                !FetchManager.IsFetchablePickup(pickup, chore, chore.destination))
                return;
        }
        FilterDeliveries(pickup);
    }

    internal static void FilterDeliveries(Pickupable pickup)
    {
        List<Chore.Precondition.Context> contexts = DispenserFetchAreaScopePatch.Destinations;
        if (!DispenserFetchAreaScopePatch.Active || contexts == null)
            return;

        bool hasFilteredDelivery = DispenserFetchFilter.FilterDeliveries(
            DispenserFetchAreaScopePatch.RootChore, pickup, contexts);
        if (!hasFilteredDelivery)
            DispenserFetchAreaScopePatch.Destinations = null;
    }
}
