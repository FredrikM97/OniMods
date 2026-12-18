using System.Collections.Generic;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace DuplicantPriorityGroups
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
    internal static class SaveRegistration
    {
        private static void Postfix(SaveGame __instance)
        {
            __instance.gameObject.AddOrGet<PriorityGroupsData>();
        }
    }

    [HarmonyPatch(typeof(MinionIdentity), "OnSpawn")]
    internal static class RestorePendingPriorities
    {
        private static void Postfix(MinionIdentity __instance)
        {
            if (__instance.addToIdentityList)
                PriorityGroupsData.Instance?.ApplyPending(__instance);
        }

        [HarmonyPatch(typeof(MinionStorage), nameof(MinionStorage.DeserializeMinion),
            new[] { typeof(UnityEngine.GameObject), typeof(UnityEngine.Vector3) })]
        internal static class RestoreStoredPriorities
        {
            private static void Postfix(UnityEngine.GameObject __result)
            {
                // Restoration copies the saved priorities after the duplicant has spawned.
                if (__result != null)
                    PriorityGroupsData.Instance?.ApplyPending(__result.GetComponent<MinionIdentity>());
            }
        }
    }

    [HarmonyPatch(typeof(JobsTableScreen), "OnActivate")]
    internal static class ScreenRegistration
    {
        private static void Postfix(JobsTableScreen __instance, Dictionary<string, TableColumn> ___columns)
        {
            __instance.gameObject.AddOrGet<PriorityGroupsScreen>().Initialize(__instance, ___columns);
        }
    }

    [HarmonyPatch(typeof(TableScreen), nameof(TableScreen.SortRows))]
    internal static class GroupRowSorting
    {
        private static void Postfix(TableScreen __instance,
            System.Comparison<IAssignableIdentity> ___active_sort_method, bool ___sort_is_reversed)
        {
            if (__instance is JobsTableScreen)
                __instance.GetComponent<PriorityGroupsScreen>()?.Arrange(___active_sort_method, ___sort_is_reversed);
        }
    }

    [HarmonyPatch(typeof(JobsTableScreen), "RefreshRows")]
    internal static class RefreshGroups
    {
        private static void Postfix(JobsTableScreen __instance)
        {
            PriorityGroupsScreen groups = __instance.GetComponent<PriorityGroupsScreen>();
            if (groups != null)
            {
                groups.RefreshLocations();
                groups.RefreshColumnLayout();
            }
        }
    }
}
