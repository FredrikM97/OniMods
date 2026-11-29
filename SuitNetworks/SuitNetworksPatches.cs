using System;
using HarmonyLib;
using UnityEngine;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(SuitLocker), "OnSpawn")]
    internal static class SuitLockerSpawnPatch
    {
        private static void Postfix(SuitLocker __instance)
        {
            SuitWorldData.Ensure();
            SuitDockAssignment assignment = __instance.gameObject.AddOrGet<SuitDockAssignment>();
            assignment.SetSuitType(SuitNetworkRules.GetSuitType(__instance));
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "EquipTo")]
    internal static class SuitPickupPatch
    {
        private static bool Prefix(SuitLocker __instance, Equipment equipment)
        {
            SuitDockAssignment assignment = __instance.GetComponent<SuitDockAssignment>();
            string groupId = assignment == null ? null : assignment.GroupId;
            if (groupId == null)
                return true;

            SuitNetwork network = SuitNetworkManager.Instance.Get(assignment.SuitType, groupId);
            if (network == null)
                return true;

            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            string duplicantId = target == null ? null : target.GetInstanceID().ToString();
            if (!network.IsAllowed(duplicantId))
                return false;

            if (target != null)
                target.AddOrGet<SuitNetworkAssociation>().SetNetwork(assignment.SuitType, groupId);
            return true;
        }
    }

    [HarmonyPatch(typeof(SuitLocker.ReturnSuitWorkable), "OnCompleteWork")]
    internal static class SuitReturnPatch
    {
        private static bool Prefix(SuitLocker.ReturnSuitWorkable __instance, WorkerBase worker)
        {
            if (worker == null)
                return true;
            SuitNetworkAssociation association = worker.gameObject.GetComponent<SuitNetworkAssociation>();
            if (association == null || !association.IsWearingSuit)
                return true;

            SuitDockAssignment destination = __instance.GetComponent<SuitDockAssignment>();
            string destinationGroup = destination == null ? null : destination.GroupId;
            string destinationKey = SuitNetworkRules.NetworkKey(destination == null ? "Atmo" : destination.SuitType, destinationGroup);
            string sourceKey = SuitNetworkRules.NetworkKey(association.SuitType, association.NetworkId);
            if (SuitNetworkRules.NetworksMatch(sourceKey, destinationKey))
                return true;

            SuitLocker locker = __instance.GetComponent<SuitLocker>();
            if (locker != null)
                locker.DropSuit();
            return false;
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "UnequipFrom")]
    internal static class SuitUnequipPatch
    {
        private static void Postfix(Equipment equipment)
        {
            GameObject target = equipment == null ? null : equipment.GetTargetGameObject();
            if (target != null)
            {
                SuitNetworkAssociation association = target.GetComponent<SuitNetworkAssociation>();
                if (association != null)
                    association.Clear();
            }
        }
    }

    [HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
    internal static class SuitNetworksScreenRegistrationPatch
    {
        private static void Postfix(DetailsScreen __instance, System.Collections.Generic.List<DetailsScreen.SideScreenRef> ___sideScreens)
        {
            SuitNetworksSideScreen.Register(__instance, ___sideScreens);
        }
    }
}
