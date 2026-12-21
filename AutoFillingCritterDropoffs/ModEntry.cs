using System;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace AutoFillingCritterDropoffs
{
    [HarmonyPatch(typeof(Game), "OnDestroy")]
    internal static class RequestManagerCleanup
    {
        private static void Prefix()
        {
            CritterRequests.Reset();
        }
    }

    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
    internal static class RequestManagerRegistration
    {
        private static void Postfix(SaveGame __instance)
        {
            __instance.gameObject.AddOrGet<CritterRequests>();
        }
    }

    [HarmonyPatch(typeof(CreatureDeliveryPoint), "OnSpawn")]
    internal static class DropOffRegistration
    {
        private static void Postfix(CreatureDeliveryPoint __instance)
        {
            if (CritterRequests.Instance == null)
                throw new InvalidOperationException("[AutoFillingCritterDropoffs] Critter request manager is missing.");
            CritterRequests.Instance.Register(__instance);
        }
    }

    [HarmonyPatch(typeof(CreatureDeliveryPoint), "OnCleanUp")]
    internal static class DropOffRemoval
    {
        private static void Prefix(CreatureDeliveryPoint __instance)
        {
            CritterRequests.Instance?.Unregister(__instance);
        }
    }
}
