using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(SuitLocker), "EquipTo")]
    internal static class SuitPickupPatch
    {
        internal static bool Prefix(SuitLocker __instance, Equipment equipment, out KPrefabID __state)
        {
            __state = null;
            SuitDockAssignment assignment = __instance.GetComponent<SuitDockAssignment>();
            SuitNetwork network = assignment == null ? null : assignment.Network;
            if (network != null)
            {
                GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
                KPrefabID prefabId = target == null ? null : target.GetComponent<KPrefabID>();
                string duplicantId = prefabId == null
                    ? null
                    : SuitNetworkRules.GetDuplicantId(prefabId.InstanceID);
                if (!network.IsAllowed(duplicantId))
                    return false;
            }

            __state = __instance.GetStoredOutfit();
            return true;
        }

        internal static void Postfix(SuitLocker __instance, Equipment equipment, KPrefabID __state)
        {
            if (__state == null || equipment == null ||
                equipment.GetAssignable(Db.Get().AssignableSlots.Suit) != __state.GetComponent<Assignable>())
                return;

            GameObject target = equipment.GetTargetGameObject();
            SuitDockAssignment assignment = __instance.GetComponent<SuitDockAssignment>();
            if (target != null)
                target.AddOrGet<SuitNetworkAssociation>().SetNetwork(
                    assignment == null ? SuitNetworkRules.GetSuitType(__instance) : assignment.SuitType,
                    assignment == null ? null : assignment.GroupId);
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "UnequipFrom")]
    internal static class SuitReturnPatch
    {
        internal static bool Prefix(SuitLocker __instance, Equipment equipment)
        {
            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            SuitNetworkAssociation association = target == null ? null : target.GetComponent<SuitNetworkAssociation>();
            return SuitNetworkRules.CanReturnToDock(association, __instance);
        }
    }

    [HarmonyPatch(typeof(Equipment), "Unequip")]
    internal static class SuitUnequipPatch
    {
        internal static void Postfix(Equipment __instance, Equippable equippable)
        {
            if (equippable == null || equippable.slot != Db.Get().AssignableSlots.Suit)
                return;

            GameObject target = __instance.GetTargetGameObject();
            SuitNetworkAssociation association = target == null ? null : target.GetComponent<SuitNetworkAssociation>();
            if (association != null)
                association.Clear();
        }
    }

    [HarmonyPatch]
    internal static class SuitMarkerReturnPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("SuitMarker+UnequipSuitReactable"), "Run");
        }

        internal static bool Prefix(object __instance)
        {
            SuitMarkerAccessPatch.GetReactableState(__instance, out SuitMarker marker, out GameObject duplicant);
            if (marker == null || duplicant == null)
                return true;

            SuitNetworkAssociation association = duplicant.GetComponent<SuitNetworkAssociation>();
            if (association == null || !association.IsWearingSuit)
                return true;

            Navigator navigator = duplicant.GetComponent<Navigator>();
            Equipment equipment = duplicant.GetComponent<MinionIdentity>().GetEquipment();
            bool mayDropSuit = !association.RequiresMatchingDock;
            if (navigator != null && (navigator.flags & marker.PathFlag) != PathFinder.PotentialPath.Flags.None)
            {
                ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                    ListPool<SuitLocker, SuitNetwork>.Allocate();
                SuitLocker locker;
                try
                {
                    marker.GetAttachedLockers(lockers);
                    if (!association.RequiresMatchingDock && !SuitNetworkRules.HasAssignedDock(lockers))
                        return true;
                    locker = SuitNetworkRules.FindReturnLocker(lockers, association);
                    if (locker == null && !association.RequiresMatchingDock &&
                        (!SuitNetworkRules.HasUnassignedDock(lockers) ||
                            (Grid.TryGetSuitMarkerFlags(Grid.PosToCell(marker), out Grid.SuitMarker.Flags unassignedFlags, out _) &&
                                (unassignedFlags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0)))
                        mayDropSuit = false;
                    if (locker == null && !mayDropSuit &&
                        Grid.TryGetSuitMarkerFlags(Grid.PosToCell(marker), out Grid.SuitMarker.Flags flags, out _) &&
                        !SuitNetworkRules.RequiresReturnVacancy(
                            (flags & Grid.SuitMarker.Flags.OnlyTraverseIfUnequipAvailable) != 0) &&
                        SuitNetworkRules.FindReturnLocker(lockers, association, requireVacancy: false) != null)
                        mayDropSuit = true;
                }
                finally
                {
                    lockers.Recycle();
                }
                if (locker != null)
                {
                    locker.UnequipFrom(equipment);
                    navigator.GetSMI<SuitWearer.Instance>().UnreserveSuits();
                    SuitMarkerAccessPatch.RefreshMarker(marker);
                    return false;
                }
            }

            if (!mayDropSuit)
            {
                SuitWearer.Instance suitWearer = duplicant.GetSMI<SuitWearer.Instance>();
                if (suitWearer != null)
                    suitWearer.UnreserveSuits();
                if (navigator != null)
                    navigator.Stop();
                return false;
            }

            Assignable suit = equipment.GetAssignable(Db.Get().AssignableSlots.Suit);
            if (suit != null)
            {
                suit.Unassign();
                var notification = new Notification(STRINGS.MISC.NOTIFICATIONS.SUIT_DROPPED.NAME,
                    NotificationType.BadMinor,
                    (notifications, data) => STRINGS.MISC.NOTIFICATIONS.SUIT_DROPPED.TOOLTIP);
                suit.GetComponent<Notifier>().Add(notification);
            }
            return false;
        }
    }
}
