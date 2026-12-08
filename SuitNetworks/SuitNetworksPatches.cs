using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SuitNetworks
{
    [HarmonyPatch(typeof(Game), "OnDestroy")]
    internal static class SuitNetworksCleanupPatch
    {
        private static void Prefix()
        {
            // Scene loading skips KMonoBehaviour.OnCleanUp.
            SuitWorldData.Reset();
            SuitNetworkManager.Reset();
            SuitDockAssignment.Reset();
            SuitNetworksSideScreen.Reset();
            SuitNetworkManagerDialog.Reset();
        }
    }

    [HarmonyPatch(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion))]
    internal static class SuitNetworkAssociationRegistrationPatch
    {
        private static void Postfix(GameObject __result)
        {
            __result.AddOrGet<SuitNetworkAssociation>();
        }
    }

    [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
    internal static class SuitWorldDataRegistrationPatch
    {
        private static void Postfix(SaveGame __instance)
        {
            __instance.gameObject.AddOrGet<SuitWorldData>();
        }
    }

    [HarmonyPatch]
    internal static class SuitDockAssignmentRegistrationPatch
    {
        private static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SuitLockerConfig), "DoPostConfigureComplete");
            yield return AccessTools.Method(typeof(JetSuitLockerConfig), "DoPostConfigureComplete");
            yield return AccessTools.Method(typeof(LeadSuitLockerConfig), "DoPostConfigureComplete");
        }

        private static void Postfix(GameObject go)
        {
            go.AddOrGet<SuitDockAssignment>();
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "OnSpawn")]
    internal static class SuitLockerSpawnPatch
    {
        private static void Postfix(SuitLocker __instance)
        {
            SuitDockAssignment assignment = __instance.gameObject.AddOrGet<SuitDockAssignment>();
            assignment.SetSuitType(SuitNetworkRules.GetSuitType(__instance));
        }
    }

    [HarmonyPatch]
    internal static class SuitMarkerAccessPatch
    {
        private static readonly Type EquipReactableType =
            AccessTools.TypeByName("SuitMarker+EquipSuitReactable");
        private static readonly FieldInfo MarkerField = AccessTools.Field(
            AccessTools.TypeByName("SuitMarker+SuitMarkerReactable"), "suitMarker");
        private static readonly FieldInfo ReactorField = AccessTools.Field(
            typeof(Reactable), "reactor");
        private static readonly MethodInfo MarkerUpdate = AccessTools.Method(
            typeof(SuitMarker), "Update");

        private static MethodBase TargetMethod()
        {
            Type reactableType = AccessTools.TypeByName("SuitMarker+SuitMarkerReactable");
            return AccessTools.Method(reactableType, "Update");
        }

        private static bool Prefix(object __instance)
        {
            if (!EquipReactableType.IsInstanceOfType(__instance) || !SuitNetworkManager.Instance.HasNetworks)
                return true;

            GetReactableState(__instance, out SuitMarker marker, out GameObject duplicant);
            if (marker == null || duplicant == null)
                return true;

            if (!HasAssignedDock(marker))
                return true;

            Operational operational = marker.GetComponent<Operational>();
            if (operational != null && !operational.IsOperational)
                return true;

            if (HasAllowedSuitLocker(marker, GetDuplicantInstanceId(duplicant)))
                return true;

            SuitWearer.Instance suitWearer = duplicant.GetSMI<SuitWearer.Instance>();
            if (suitWearer != null)
                suitWearer.UnreserveSuits();
            Navigator navigator = duplicant.GetComponent<Navigator>();
            if (navigator != null)
                navigator.Stop();
            ((Reactable)__instance).Cleanup();
            return false;
        }

        internal static MethodBase TargetMethodForEquip()
        {
            return AccessTools.Method(EquipReactableType, "Run");
        }

        internal static bool EquipPrefix(object __instance)
        {
            if (!SuitNetworkManager.Instance.HasNetworks)
                return true;
            GetReactableState(__instance, out SuitMarker marker, out GameObject duplicant);
            if (marker == null || duplicant == null)
                return true;

            if (!HasAssignedDock(marker))
                return true;

            SuitLocker locker = FindAllowedSuitLocker(marker, duplicant);
            if (locker == null)
                return false;

            MinionIdentity identity = duplicant.GetComponent<MinionIdentity>();
            Equipment equipment = identity == null ? null : identity.GetEquipment();
            if (equipment == null)
                return false;

            locker.EquipTo(equipment);
            SuitWearer.Instance suitWearer = duplicant.GetSMI<SuitWearer.Instance>();
            if (suitWearer != null)
                suitWearer.UnreserveSuits();
            RefreshMarker(marker);
            return false;
        }

        internal static void GetReactableState(object reactable, out SuitMarker marker,
            out GameObject duplicant)
        {
            marker = MarkerField.GetValue(reactable) as SuitMarker;
            duplicant = ReactorField.GetValue(reactable) as GameObject;
        }

        internal static void RefreshMarker(SuitMarker marker)
        {
            if (MarkerUpdate != null)
                MarkerUpdate.Invoke(marker, null);
        }

        private static int GetDuplicantInstanceId(GameObject duplicant)
        {
            KPrefabID prefabId = duplicant.GetComponent<KPrefabID>();
            return prefabId == null ? -1 : prefabId.InstanceID;
        }

        private static bool HasAssignedDock(SuitMarker marker)
        {
            ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                ListPool<SuitLocker, SuitNetwork>.Allocate();
            try
            {
                marker.GetAttachedLockers(lockers);
                return SuitNetworkRules.HasAssignedDock(lockers);
            }
            finally
            {
                lockers.Recycle();
            }
        }

        private static SuitLocker FindAllowedSuitLocker(SuitMarker marker, GameObject duplicant)
        {
            int duplicantInstanceId = GetDuplicantInstanceId(duplicant);
            string duplicantId = null;
            SuitLocker selected = null;
            float selectedScore = -1f;
            ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                ListPool<SuitLocker, SuitNetwork>.Allocate();
            try
            {
                marker.GetAttachedLockers(lockers);
                foreach (SuitLocker locker in lockers)
                {
                    if (locker == null || locker.GetPartiallyChargedOutfit() == null ||
                        !CanUseLocker(locker, duplicantInstanceId, ref duplicantId))
                        continue;

                    float score = locker.GetSuitScore();
                    if (score >= 1f)
                    {
                        selected = locker;
                        break;
                    }
                    if (selected == null || score > selectedScore)
                    {
                        selected = locker;
                        selectedScore = score;
                    }
                }
                return selected;
            }
            finally
            {
                lockers.Recycle();
            }
        }

        private static bool HasAllowedSuitLocker(SuitMarker marker, int duplicantInstanceId)
        {
            string duplicantId = null;
            ListPool<SuitLocker, SuitNetwork>.PooledList lockers =
                ListPool<SuitLocker, SuitNetwork>.Allocate();
            try
            {
                marker.GetAttachedLockers(lockers);
                foreach (SuitLocker locker in lockers)
                {
                    if (locker != null && locker.GetPartiallyChargedOutfit() != null &&
                        CanUseLocker(locker, duplicantInstanceId, ref duplicantId))
                        return true;
                }
                return false;
            }
            finally
            {
                lockers.Recycle();
            }
        }

        private static bool CanUseLocker(SuitLocker locker, int duplicantInstanceId, ref string duplicantId)
        {
            SuitDockAssignment assignment = locker.GetComponent<SuitDockAssignment>();
            SuitNetwork network = assignment == null
                ? null
                : assignment.Network;
            if (network == null)
                return true;
            if (duplicantId == null && duplicantInstanceId >= 0)
                duplicantId = SuitNetworkRules.GetDuplicantId(duplicantInstanceId);
            return network.IsAllowed(duplicantId);
        }
    }

    [HarmonyPatch]
    internal static class SuitMarkerEquipPatch
    {
        private static MethodBase TargetMethod()
        {
            return SuitMarkerAccessPatch.TargetMethodForEquip();
        }

        private static bool Prefix(object __instance)
        {
            return SuitMarkerAccessPatch.EquipPrefix(__instance);
        }
    }

}
