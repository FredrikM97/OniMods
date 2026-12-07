using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace WhichPlantDied
{
    [HarmonyPatch(typeof(CritterTrapPlant), nameof(CritterTrapPlant.CreateDeathNotification))]
    internal static class CritterTrapDeathNotificationPatch
    {
        internal static void Postfix(CritterTrapPlant __instance, Notification __result)
        {
            if (__result != null)
                PlantDeathNotificationPatch.Attach(__result, Grid.PosToCell(__instance), __instance.transform.position);
        }
    }

    [HarmonyPatch]
    internal static class BranchingPlantDeathNotificationPatch
    {
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type type in new[] {
                typeof(SpaceTreePlant), typeof(SeaTreeRoot), typeof(SeaTreeBranch),
                typeof(VineMother), typeof(VineBranch)
            })
            {
                MethodInfo method = AccessTools.DeclaredMethod(type, "CreateDeathNotification");
                if (method == null)
                    throw new MissingMethodException(type.FullName, "CreateDeathNotification");
                yield return method;
            }
        }

        internal static void Postfix(StateMachine.Instance smi, Notification __result)
        {
            if (__result != null)
                PlantDeathNotificationPatch.Attach(__result, Grid.PosToCell(smi), smi.transform.position);
        }
    }
}
