using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using UnityEngine;

namespace SuitDockResupply
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch]
    internal static class SuitRegistration
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(AtmoSuitConfig), "DoPostConfigure");
            yield return AccessTools.Method(typeof(JetSuitConfig), "DoPostConfigure");
            yield return AccessTools.Method(typeof(LeadSuitConfig), "DoPostConfigure");
            yield return AccessTools.Method(typeof(OxygenMaskConfig), "DoPostConfigure");
        }

        private static void Postfix(GameObject go)
        {
            go.AddOrGet<SuitOrigin>();
        }
    }

    [HarmonyPatch]
    internal static class DockRegistration
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SuitLockerConfig), "DoPostConfigureComplete");
            yield return AccessTools.Method(typeof(JetSuitLockerConfig), "DoPostConfigureComplete");
            yield return AccessTools.Method(typeof(LeadSuitLockerConfig), "DoPostConfigureComplete");
            yield return AccessTools.Method(typeof(OxygenMaskLockerConfig), "DoPostConfigureComplete");
        }

        private static void Postfix(GameObject go)
        {
            go.AddOrGet<DockResupply>();
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "EquipTo")]
    internal static class SuitPickupPatch
    {
        internal static void Prefix(SuitLocker __instance, out KPrefabID __state)
        {
            __state = __instance.GetStoredOutfit();
        }

        internal static void Postfix(SuitLocker __instance, Equipment equipment, KPrefabID __state)
        {
            if (__state == null || equipment == null ||
                equipment.GetAssignable(Db.Get().AssignableSlots.Suit) != __state.GetComponent<Assignable>())
                return;

            __instance.gameObject.AddOrGet<DockResupply>().Track(__state.GetComponent<Equippable>());
        }
    }

    [HarmonyPatch(typeof(SuitLocker), "UnequipFrom")]
    internal static class SuitReturn
    {
        internal static bool InProgress { get; private set; }

        internal static void Prefix()
        {
            InProgress = true;
        }

        internal static void Finalizer()
        {
            InProgress = false;
        }
    }

    [HarmonyPatch]
    internal static class DockCancellationPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SuitLocker), "ConfigNoSuit");
            yield return AccessTools.Method(typeof(SuitLocker), "DropSuit");
        }

        internal static void Postfix(SuitLocker __instance)
        {
            DockResupply tracker = __instance.GetComponent<DockResupply>();
            if (tracker != null)
                tracker.StopTracking();
        }
    }
}
