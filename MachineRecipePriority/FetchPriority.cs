using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachineRecipePriority
{
    // The game opens deliveries for every queued recipe at once, so whichever
    // ingredients arrive first decide what gets crafted. For reordered machines,
    // only open deliveries for one recipe at a time.
    [HarmonyPatch(typeof(ComplexFabricator), "UpdateOpenOrders")]
    internal static class OpenOrdersPatch
    {
        private static readonly System.Action<ComplexFabricator> CancelFetches =
            AccessTools.MethodDelegate<System.Action<ComplexFabricator>>(
                AccessTools.Method(typeof(ComplexFabricator), "CancelFetches"));

        private static readonly System.Action<ComplexFabricator,
            DictionaryPool<Tag, float, ComplexFabricator>.PooledDictionary> UpdateFetches =
            AccessTools.MethodDelegate<System.Action<ComplexFabricator,
                DictionaryPool<Tag, float, ComplexFabricator>.PooledDictionary>>(
                AccessTools.Method(typeof(ComplexFabricator), "UpdateFetches"));

        private static readonly System.Action<ComplexFabricator, Dictionary<Tag, float>> UpdateMaterialNeeds =
            AccessTools.MethodDelegate<System.Action<ComplexFabricator, Dictionary<Tag, float>>>(
                AccessTools.Method(typeof(ComplexFabricator), "UpdateMaterialNeeds"));

        private static bool Prefix(ComplexFabricator __instance, ComplexRecipe[] ___recipe_list,
            List<int> ___openOrderCounts, List<FetchList2> ___fetchListList, ref bool ___hasOpenOrders)
        {
            RecipePriority priority = __instance.GetComponent<RecipePriority>();
            if (priority == null || !priority.IsCustomized)
                return true;

            bool cancel = false;
            ___hasOpenOrders = false;
            for (int i = 0; i < ___recipe_list.Length; i++)
            {
                int count = __instance.GetRecipePrefetchCount(___recipe_list[i]);
                if (count > 0)
                    ___hasOpenOrders = true;
                if (count < ___openOrderCounts[i])
                    cancel = true;
                ___openOrderCounts[i] = count;
            }

            int target = priority.FetchTarget;
            bool keepTarget = target >= 0 && target < ___openOrderCounts.Count && ___openOrderCounts[target] > 0 &&
                FetchTargets.DeliveryInProgress(___fetchListList);
            if (!keepTarget)
                target = FetchTargets.Choose(__instance, priority, ___recipe_list);
            if (target != priority.FetchTarget)
            {
                cancel = true;
                priority.FetchTarget = target;
            }

            var available = DictionaryPool<Tag, float, ComplexFabricator>.Allocate();
            var missingMass = DictionaryPool<Tag, float, ComplexFabricator>.Allocate();
            var missingUnits = DictionaryPool<Tag, float, ComplexFabricator>.Allocate();
            if (target >= 0)
            {
                int count = ___openOrderCounts[target];
                foreach (ComplexRecipe.RecipeElement ingredient in ___recipe_list[target].ingredients)
                {
                    Tag material = ingredient.material;
                    if (!available.TryGetValue(material, out float stored))
                        stored = __instance.inStorage.GetAmountAvailable(material);
                    float required = ingredient.amount * count;
                    float missing = required - stored;
                    if (missing > 0f)
                    {
                        missingUnits.TryGetValue(material, out float units);
                        missingMass.TryGetValue(material, out float mass);
                        missingUnits[material] = units + missing;
                        missingMass[material] = mass + missing * FetchChore.GetMassPerUnit(material);
                        available[material] = 0f;
                    }
                    else
                    {
                        available[material] = stored - required;
                    }
                }
            }

            if (cancel)
                CancelFetches(__instance);
            if (missingMass.Count > 0)
                UpdateFetches(__instance, missingMass);
            UpdateMaterialNeeds(__instance, missingUnits);
            available.Recycle();
            missingMass.Recycle();
            missingUnits.Recycle();
            return false;
        }
    }

    // Switch deliveries when a higher-ranked recipe's ingredients appear, or when
    // the current recipe's ingredients run out.
    [HarmonyPatch(typeof(ComplexFabricator), "RefreshAndStartNextOrder")]
    internal static class FetchTargetRefresh
    {
        private static void Prefix(ComplexFabricator __instance, ComplexRecipe[] ___recipe_list,
            List<FetchList2> ___fetchListList, bool ___queueDirty, Operational ___operational)
        {
            // The game skips the queue when the machine is off, and a dirty queue already
            // chooses a new fetch target in UpdateOpenOrders.
            if (___queueDirty || ___operational == null || !___operational.IsOperational)
                return;
            RecipePriority priority = __instance.GetComponent<RecipePriority>();
            if (priority == null || !priority.IsCustomized || FetchTargets.DeliveryInProgress(___fetchListList))
                return;
            if (FetchTargets.Choose(__instance, priority, ___recipe_list) != priority.FetchTarget)
                __instance.SetQueueDirty();
        }
    }

    internal static class FetchTargets
    {
        internal static int Choose(ComplexFabricator fabricator, RecipePriority priority, ComplexRecipe[] recipes)
        {
            return priority.ChooseFetchTarget(recipes, fabricator, IsOpen, CanFetchDelegate);
        }

        private static readonly Func<ComplexFabricator, ComplexRecipe, bool> IsOpen =
            (fabricator, recipe) => fabricator.GetRecipePrefetchCount(recipe) > 0;

        private static readonly Func<ComplexFabricator, ComplexRecipe, bool> CanFetchDelegate = CanFetch;

        // Keeps the current target while an item is being carried, since carried
        // items are not counted as available.
        internal static bool DeliveryInProgress(List<FetchList2> fetchLists)
        {
            foreach (FetchList2 fetchList in fetchLists)
            {
                if (fetchList.InProgress)
                    return true;
            }
            return false;
        }

        private static bool CanFetch(ComplexFabricator fabricator, ComplexRecipe recipe)
        {
            WorldInventory inventory = ClusterManager.Instance.GetWorld(fabricator.GetMyWorldId())?.worldInventory;
            foreach (ComplexRecipe.RecipeElement ingredient in recipe.ingredients)
            {
                if (!fabricator.allowManualFluidDelivery)
                {
                    Element element = ElementLoader.GetElement(ingredient.material);
                    if (element != null && (element.IsLiquid || element.IsGas))
                        continue;
                }
                float missing = ingredient.amount - fabricator.inStorage.GetAmountAvailable(ingredient.material);
                if (missing < PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT)
                    continue;
                if (inventory == null ||
                    FetchableAmount(inventory, ingredient.material, fabricator.ForbiddenTags, missing) < missing)
                    return false;
            }
            return true;
        }

        private static float FetchableAmount(WorldInventory inventory, Tag material, Tag[] forbiddenTags,
            float wanted)
        {
            ICollection<Pickupable> pickupables = inventory.GetPickupables(material);
            if (pickupables == null)
                return 0f;
            float total = 0f;
            foreach (Pickupable pickupable in pickupables)
            {
                if (pickupable == null)
                    continue;
                KPrefabID id = pickupable.KPrefabID;
                if (id.HasTag(GameTags.StoredPrivate) || (forbiddenTags != null && id.HasAnyTags(forbiddenTags)))
                    continue;
                Storage storage = pickupable.storage;
                if (storage != null && !storage.allowItemRemoval)
                    continue;
                total += pickupable.TotalAmount;
                if (total >= wanted)
                    break;
            }
            return total;
        }
    }
}
