using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace MachineRecipePriority
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RecipePriority : KMonoBehaviour, ISaveLoadable
    {
        [Serialize]
        private List<string> order = new List<string>();

        internal bool IsCustomized => order.Count > 0;

        // Recipe index whose ingredients are currently being fetched; not saved.
        internal int FetchTarget = -1;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        internal int Rank(string recipeId)
        {
            int index = order.IndexOf(recipeId);
            return index < 0 ? int.MaxValue - 1 : index;
        }

        internal List<ComplexRecipe> QueuedRecipes(ComplexFabricator fabricator)
        {
            var result = new List<ComplexRecipe>();
            foreach (ComplexRecipe recipe in fabricator.GetRecipes())
            {
                if (fabricator.IsRecipeQueued(recipe))
                    result.Add(recipe);
            }
            // List.Sort is not stable; retain the game's recipe order for new entries.
            var original = new Dictionary<string, int>();
            for (int i = 0; i < result.Count; i++)
                original[result[i].id] = i;
            result.Sort((a, b) =>
            {
                int comparison = Rank(a.id).CompareTo(Rank(b.id));
                return comparison != 0 ? comparison : original[a.id].CompareTo(original[b.id]);
            });
            return result;
        }

        // Picks the highest-ranked open recipe whose ingredients can be fetched,
        // or the highest-ranked open recipe when none can.
        internal int ChooseFetchTarget(IList<ComplexRecipe> recipes, Func<ComplexRecipe, bool> isOpen,
            Func<ComplexRecipe, bool> canFetch)
        {
            var open = new List<int>();
            for (int i = 0; i < recipes.Count; i++)
            {
                if (isOpen(recipes[i]))
                    open.Add(i);
            }
            open.Sort((a, b) =>
            {
                int comparison = Rank(recipes[a].id).CompareTo(Rank(recipes[b].id));
                return comparison != 0 ? comparison : a.CompareTo(b);
            });
            foreach (int index in open)
            {
                if (canFetch(recipes[index]))
                    return index;
            }
            return open.Count > 0 ? open[0] : -1;
        }

        internal void Move(ComplexFabricator fabricator, string recipeId, int destinationIndex)
        {
            List<ComplexRecipe> queued = QueuedRecipes(fabricator);
            int index = queued.FindIndex(recipe => recipe.id == recipeId);
            if (index < 0 || destinationIndex < 0 || destinationIndex >= queued.Count || index == destinationIndex)
                return;

            foreach (ComplexRecipe recipe in queued)
            {
                if (!order.Contains(recipe.id))
                    order.Add(recipe.id);
            }

            var slots = new List<int>(queued.Count);
            foreach (ComplexRecipe recipe in queued)
                slots.Add(order.IndexOf(recipe.id));
            ComplexRecipe moved = queued[index];
            queued.RemoveAt(index);
            queued.Insert(destinationIndex, moved);
            for (int i = 0; i < slots.Count; i++)
                order[slots[i]] = queued[i].id;
            fabricator.SetQueueDirty();
        }

        internal void SetDisplayedOrder(ComplexFabricator fabricator, List<string> recipeIds)
        {
            foreach (ComplexRecipe recipe in fabricator.GetRecipes())
            {
                if (!order.Contains(recipe.id))
                    order.Add(recipe.id);
            }
            var slots = new List<int>(recipeIds.Count);
            foreach (string id in recipeIds)
                slots.Add(order.IndexOf(id));
            slots.Sort();
            for (int i = 0; i < slots.Count; i++)
                order[slots[i]] = recipeIds[i];
            fabricator.SetQueueDirty();
        }

        private void OnCopySettings(object data)
        {
            GameObject source = data as GameObject;
            RecipePriority other = source != null ? source.GetComponent<RecipePriority>() : null;
            if (other == null)
                return;

            order = new List<string>(other.order);
            ComplexFabricator fabricator = GetComponent<ComplexFabricator>();
            fabricator.SetQueueDirty();
            Trigger((int)GameHashes.FabricatorOrdersUpdated, fabricator);
        }
    }
}
