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
            using (var selection = new FetchSelection(fabricator))
                return priority.ChooseFetchTarget(recipes, selection, IsOpen, CanFetch);
        }

        private sealed class FetchSelection : IDisposable
        {
            private readonly Dictionary<Tag, FetchableAmountScan> amountScans =
                new Dictionary<Tag, FetchableAmountScan>();
            private readonly Dictionary<Tag, float> storedAmounts = new Dictionary<Tag, float>();
            private bool inventoryResolved;

            internal readonly ComplexFabricator Fabricator;
            internal WorldInventory Inventory { get; private set; }

            internal FetchSelection(ComplexFabricator fabricator)
            {
                Fabricator = fabricator;
            }

            internal bool CanFetch(ComplexRecipe recipe)
            {
                foreach (ComplexRecipe.RecipeElement ingredient in recipe.ingredients)
                {
                    if (!Fabricator.allowManualFluidDelivery)
                    {
                        Element element = ElementLoader.GetElement(ingredient.material);
                        if (element != null && (element.IsLiquid || element.IsGas))
                            continue;
                    }

                    float missing = ingredient.amount -
                        GetStoredAmount(ingredient.material);
                    if (missing < PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT)
                        continue;
                    ResolveInventory();
                    if (Inventory == null)
                        return false;
                    if (!amountScans.TryGetValue(ingredient.material, out FetchableAmountScan scan))
                    {
                        ICollection<Pickupable> pickupables = Inventory.GetPickupables(ingredient.material);
                        scan = new FetchableAmountScan(pickupables, Fabricator.ForbiddenTags);
                        amountScans.Add(ingredient.material, scan);
                    }
                    if (scan.AmountAvailable(missing) < missing)
                        return false;
                }
                return true;
            }

            private float GetStoredAmount(Tag material)
            {
                if (!storedAmounts.TryGetValue(material, out float amount))
                {
                    amount = Fabricator.inStorage.GetAmountAvailable(material);
                    storedAmounts.Add(material, amount);
                }
                return amount;
            }

            private void ResolveInventory()
            {
                if (inventoryResolved)
                    return;
                inventoryResolved = true;
                Inventory = ClusterManager.Instance.GetWorld(Fabricator.GetMyWorldId())?.worldInventory;
            }

            public void Dispose()
            {
                foreach (FetchableAmountScan scan in amountScans.Values)
                    scan.Dispose();
                amountScans.Clear();
            }
        }

        private sealed class FetchableAmountScan : IDisposable
        {
            private readonly Tag[] forbiddenTags;
            private IEnumerator<Pickupable> pickups;
            private float total;

            internal FetchableAmountScan(ICollection<Pickupable> available, Tag[] forbiddenTags)
            {
                this.forbiddenTags = forbiddenTags;
                pickups = available == null ? null : available.GetEnumerator();
            }

            internal float AmountAvailable(float wanted)
            {
                while (total < wanted && pickups != null)
                {
                    if (!pickups.MoveNext())
                    {
                        Dispose();
                        break;
                    }

                    Pickupable pickupable = pickups.Current;
                    if (pickupable == null)
                        continue;
                    KPrefabID id = pickupable.KPrefabID;
                    if (id.HasTag(GameTags.StoredPrivate) ||
                        (forbiddenTags != null && id.HasAnyTags(forbiddenTags)))
                        continue;
                    Storage storage = pickupable.storage;
                    if (storage != null && !storage.allowItemRemoval)
                        continue;
                    total += pickupable.TotalAmount;
                }
                return total;
            }

            public void Dispose()
            {
                pickups?.Dispose();
                pickups = null;
            }
        }

        private static readonly Func<FetchSelection, ComplexRecipe, bool> IsOpen =
            (selection, recipe) => selection.Fabricator.GetRecipePrefetchCount(recipe) > 0;

        private static readonly Func<FetchSelection, ComplexRecipe, bool> CanFetch =
            (selection, recipe) => selection.CanFetch(recipe);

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
    }
}
