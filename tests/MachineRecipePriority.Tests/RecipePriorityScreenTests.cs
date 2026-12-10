using MachineRecipePriority;
using UnityEngine;

public sealed class RecipePriorityScreenTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefreshDuringGameEnumerationPreservesGameListAndAppliesVisualOrder(bool customized)
    {
        var (screen, priority, fabricator, entries, categories) = Create();
        if (customized)
            priority.SetDisplayedOrder(fabricator, new List<string> { "C", "A", "B" });
        GameObject[] original = entries.ToArray();
        screen.Initialize(fabricator, entries, categories);

        int visited = 0;
        entries.ForEach(_ =>
        {
            screen.RefreshOrder();
            visited++;
        });

        Assert.Equal(3, visited);
        Assert.Equal(original, entries);
        Assert.Equal(customized ? new[] { 1, 2, 0 } : new[] { 0, 1, 2 },
            entries.Select(entry => entry.transform.GetSiblingIndex()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DragDuringGameEnumerationPreservesGameListAndCommitsOrRestoresOrder(bool commit)
    {
        var (screen, priority, fabricator, entries, categories) = Create();
        screen.Initialize(fabricator, entries, categories);
        GameObject[] original = entries.ToArray();
        RecipePriorityRow row = entries[2].GetComponent<RecipePriorityRow>();

        int visited = 0;
        entries.ForEach(_ =>
        {
            if (visited == 0)
            {
                Assert.True(screen.BeginDrag(row));
                screen.Reposition(row, new Vector2(0, 100), null);
                Assert.Equal(0, row.transform.GetSiblingIndex());
                screen.EndDrag(row, commit);
            }
            visited++;
        });

        Assert.Equal(3, visited);
        Assert.Equal(original, entries);
        Assert.Equal(commit ? new[] { 1, 2, 0 } : new[] { 0, 1, 2 },
            entries.Select(entry => entry.transform.GetSiblingIndex()));
        Assert.Equal(commit, priority.IsCustomized);
        Assert.Equal(commit ? new[] { "C", "A", "B" } : new[] { "A", "B", "C" },
            priority.QueuedRecipes(fabricator).Select(recipe => recipe.id));
    }

    private static (RecipePriorityScreen, RecipePriority, ComplexFabricator, List<GameObject>,
        Dictionary<GameObject, List<ComplexRecipe>>) Create()
    {
        var machine = new GameObject();
        RecipePriority priority = machine.AddComponent<RecipePriority>();
        ComplexFabricator fabricator = machine.AddComponent<ComplexFabricator>();
        RecipePriorityScreen screen = new GameObject().AddComponent<RecipePriorityScreen>();
        var parent = new GameObject();
        var entries = new List<GameObject>();
        var categories = new Dictionary<GameObject, List<ComplexRecipe>>();
        foreach (string id in new[] { "A", "B", "C" })
        {
            var recipe = new ComplexRecipe { id = id };
            fabricator.Recipes.Add(recipe);
            fabricator.Queued.Add(id);
            var entry = new GameObject();
            entry.transform.SetParent(parent.transform, false);
            entry.transform.localPosition = new Vector3(0, -entries.Count * 50, 0);
            entries.Add(entry);
            categories.Add(entry, new List<ComplexRecipe> { recipe });
        }
        return (screen, priority, fabricator, entries, categories);
    }
}
