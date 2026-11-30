using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(SuitMarker), "Update")]
    internal static class SuitMarkerDockRefreshPatch
    {
        [ThreadStatic]
        internal static bool CollectingDocks;

        internal static void Prefix(out bool __state)
        {
            __state = CollectingDocks;
            CollectingDocks = SuitNetworkNavigation.ShouldUpdateDocks;
        }

        internal static void Finalizer(bool __state)
        {
            CollectingDocks = __state;
        }
    }

    [HarmonyPatch(typeof(SuitMarker), nameof(SuitMarker.GetAttachedLockers))]
    internal static class SuitMarkerDockSnapshotPatch
    {
        internal static void Postfix(List<SuitLocker> suit_lockers, int ___cell)
        {
            // Only observe the marker's normal refresh, not additional action-time locker scans.
            if (!SuitMarkerDockRefreshPatch.CollectingDocks)
                return;

            var attached = ListPool<(string SuitType, string GroupId, bool Available, bool HasUsableSuit),
                SuitNetwork>.Allocate();
            try
            {
                foreach (SuitLocker locker in suit_lockers)
                {
                    if (locker == null)
                        continue;
                    SuitDockAssignment assignment = locker.GetComponent<SuitDockAssignment>();
                    string groupId = assignment == null ? null : assignment.GroupId;
                    attached.Add((assignment == null ? SuitNetworkRules.GetSuitType(locker) : assignment.SuitType,
                        groupId, locker.CanDropOffSuit(), locker.GetPartiallyChargedOutfit() != null));
                }
                SuitNetworkNavigation.UpdateDocks(___cell, attached);
            }
            finally
            {
                attached.Recycle();
            }
        }
    }

    [HarmonyPatch(typeof(SuitMarker), "OnCleanUp")]
    internal static class SuitMarkerDockSnapshotCleanupPatch
    {
        private static void Prefix(SuitMarker __instance)
        {
            SuitNetworkNavigation.RemoveMarker(Grid.PosToCell(__instance));
        }
    }

    [HarmonyPatch(typeof(MinionPathFinderAbilities), nameof(MinionPathFinderAbilities.TraversePath))]
    internal static class SuitReturnPathPatch
    {
        internal static bool Prefix(ref PathFinder.PotentialPath path, int from_cell,
            int ___prefabInstanceID, ref bool __result)
        {
            if (!path.HasFlag(PathFinder.PotentialPath.Flags.PerformSuitChecks) ||
                !Grid.TryGetSuitMarkerFlags(from_cell, out Grid.SuitMarker.Flags flags, out _) ||
                (flags & Grid.SuitMarker.Flags.Operational) == 0 ||
                SuitMarker.DoesTraversalDirectionRequireSuit(from_cell, path.cell, flags) ||
                !path.HasAnyFlag(PathFinder.PotentialPath.Flags.HasAtmoSuit |
                    PathFinder.PotentialPath.Flags.HasJetPack | PathFinder.PotentialPath.Flags.HasLeadSuit) ||
                SuitNetworkNavigation.CanReturnAt(___prefabInstanceID, from_cell,
                    (flags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0))
                return true;

            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Grid), "HasSuit")]
    internal static class SuitMarkerPathAccessPatch
    {
        internal static void Postfix(int cell, int minionInstanceID, ref bool __result)
        {
            if (__result && SuitNetworkNavigation.HasGroups)
                __result = SuitNetworkNavigation.CanPickUpAt(minionInstanceID, cell);
        }
    }

    [HarmonyPatch(typeof(SuitLocker.ReturnSuitWorkable), "CreateChore")]
    internal static class SuitReturnChoreAccessPatch
    {
        private static readonly Chore.Precondition MatchingDock = new Chore.Precondition
        {
            id = "SuitNetworksMatchingReturnDock",
            description = "Requires a vacant dock in the pickup group",
            fn = CanReturn
        };

        private static bool CanReturn(ref Chore.Precondition.Context context, object data)
        {
            Equipment equipment = context.consumerState.equipment;
            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            SuitNetworkAssociation association = target == null ? null : target.GetComponent<SuitNetworkAssociation>();
            SuitLocker locker = (SuitLocker)data;
            return association == null || !association.RequiresMatchingDock ||
                (locker.CanDropOffSuit() && association.CanReturnTo(locker.GetComponent<SuitDockAssignment>()));
        }

        internal static void Prefix(WorkChore<SuitLocker.ReturnSuitWorkable> ___urgentChore, out bool __state)
        {
            __state = ___urgentChore == null;
        }

        internal static void Postfix(SuitLocker.ReturnSuitWorkable __instance, bool __state,
            WorkChore<SuitLocker.ReturnSuitWorkable> ___urgentChore,
            WorkChore<SuitLocker.ReturnSuitWorkable> ___idleChore)
        {
            if (!__state)
                return;
            SuitLocker locker = __instance.GetComponent<SuitLocker>();
            ___urgentChore.AddPrecondition(MatchingDock, locker);
            ___idleChore.AddPrecondition(MatchingDock, locker);
        }
    }

    [HarmonyPatch(typeof(SuitLocker.ReturnSuitWorkable), "OnCompleteWork")]
    internal static class SuitReturnChoreCompletionPatch
    {
        internal static bool Prefix(SuitLocker.ReturnSuitWorkable __instance, WorkerBase worker)
        {
            SuitNetworkAssociation association = worker.GetComponent<SuitNetworkAssociation>();
            SuitLocker locker = __instance.GetComponent<SuitLocker>();
            if (association == null || !association.RequiresMatchingDock ||
                (locker.CanDropOffSuit() && association.CanReturnTo(locker.GetComponent<SuitDockAssignment>())))
                return true;

            __instance.CancelChore();
            __instance.CreateChore();
            return false;
        }
    }
}
