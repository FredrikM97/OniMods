using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using UnityEngine;

namespace MachineRecipePriority
{
    public sealed class ModEntry : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary(false);
        }
    }

    [HarmonyPatch(typeof(ComplexFabricatorSideScreen), "UpdateQueueCountLabels")]
    internal static class RecipeScreenRefresh
    {
        private static void Postfix(ComplexFabricatorSideScreen __instance)
        {
            __instance.GetComponent<RecipePriorityScreen>()?.RefreshOrder();
        }
    }

    [HarmonyPatch(typeof(ComplexFabricator), "OnPrefabInit")]
    internal static class FabricatorRegistration
    {
        private static void Postfix(ComplexFabricator __instance)
        {
            __instance.gameObject.AddOrGet<RecipePriority>();
        }
    }

    [HarmonyPatch(typeof(ComplexFabricatorSideScreen), "Initialize")]
    internal static class RecipeScreenInitialization
    {
        private static void Postfix(ComplexFabricatorSideScreen __instance, ComplexFabricator target,
            List<GameObject> ___recipeToggles, Dictionary<GameObject, List<ComplexRecipe>> ___recipeCategoryToggleMap)
        {
            if (target != null && target.GetComponent<RecipePriority>() != null)
                __instance.gameObject.AddOrGet<RecipePriorityScreen>().Initialize(target, ___recipeToggles,
                    ___recipeCategoryToggleMap);
        }
    }

    [HarmonyPatch]
    internal static class NextOrderPatch
    {
        private static readonly Func<ComplexFabricator, ComplexRecipe, Storage, bool> HasIngredients =
            AccessTools.MethodDelegate<Func<ComplexFabricator, ComplexRecipe, Storage, bool>>(
                AccessTools.Method(typeof(ComplexFabricator), "HasIngredients"));

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ComplexFabricator), "ValidateNextOrder");
            yield return AccessTools.Method(typeof(ComplexFabricator), "AdvanceNextOrder");
        }

        private static bool Prefix(ComplexFabricator __instance, ComplexRecipe[] ___recipe_list,
            ref int ___nextOrderIdx, ref bool ___nextOrderIsWorkable)
        {
            RecipePriority priority = __instance.GetComponent<RecipePriority>();
            if (priority == null || !priority.IsCustomized)
                return true;

            int bestIndex = -1;
            int bestRank = int.MaxValue;
            for (int i = 0; i < ___recipe_list.Length; i++)
            {
                ComplexRecipe recipe = ___recipe_list[i];
                int rank = priority.Rank(recipe.id);
                if (rank < bestRank && __instance.GetRecipePrefetchCount(recipe) > 0 &&
                    HasIngredients(__instance, recipe, __instance.inStorage))
                {
                    bestIndex = i;
                    bestRank = rank;
                }
            }

            ___nextOrderIsWorkable = bestIndex >= 0;
            if (bestIndex >= 0)
                ___nextOrderIdx = bestIndex;
            return false;
        }
    }
}
