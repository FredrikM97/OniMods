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

        internal void Move(ComplexFabricator fabricator, string recipeId, int direction)
        {
            List<ComplexRecipe> queued = QueuedRecipes(fabricator);
            int index = queued.FindIndex(recipe => recipe.id == recipeId);
            int other = index + direction;
            if (index < 0 || other < 0 || other >= queued.Count)
                return;

            foreach (ComplexRecipe recipe in queued)
            {
                if (!order.Contains(recipe.id))
                    order.Add(recipe.id);
            }
            int first = order.IndexOf(queued[index].id);
            int second = order.IndexOf(queued[other].id);
            string item = order[first];
            order[first] = order[second];
            order[second] = item;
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
