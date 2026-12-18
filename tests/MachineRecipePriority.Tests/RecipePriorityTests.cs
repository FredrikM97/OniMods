using MachineRecipePriority;
using UnityEngine;

public sealed class RecipePriorityTests
{
    [Theory]
    [InlineData("D", 0, "D,A,B,C")]
    [InlineData("A", 3, "B,C,D,A")]
    [InlineData("B", 2, "A,C,B,D")]
    public void DragMovesRecipeToRequestedPosition(string recipe, int destination, string expected)
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C", "D");

        priority.Move(fabricator, recipe, destination);

        Assert.Equal(expected.Split(','), Ordered(priority, fabricator));
        Assert.Equal(1, fabricator.DirtyCount);
        Assert.True(priority.IsCustomized);
    }

    [Fact]
    public void DraggingWithoutChangingPositionLeavesVanillaOrderEnabled()
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C");

        priority.Move(fabricator, "B", 1);
        priority.Move(fabricator, "missing", 0);
        priority.Move(fabricator, "A", 3);

        Assert.False(priority.IsCustomized);
        Assert.Equal(0, fabricator.DirtyCount);
    }

    [Fact]
    public void MovingQueuedRecipesPreservesPositionsOfTemporarilyUnqueuedRecipes()
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C", "D");
        priority.Move(fabricator, "D", 0);
        fabricator.Queued.Remove("B");

        priority.Move(fabricator, "C", 0);

        Assert.Equal(new[] { "C", "D", "A" }, Ordered(priority, fabricator));
        fabricator.Queued.Add("B");
        Assert.Equal(new[] { "C", "D", "B", "A" }, Ordered(priority, fabricator));
    }

    [Fact]
    public void NewQueuedRecipeCanBeDraggedAheadOfPreviouslyRankedRecipes()
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C");
        fabricator.Queued.Remove("C");
        priority.Move(fabricator, "B", 0);
        fabricator.Queued.Add("C");

        priority.Move(fabricator, "C", 0);

        Assert.Equal(new[] { "C", "B", "A" }, Ordered(priority, fabricator));
    }

    [Fact]
    public void ReorderingNativeEntriesIncludesRecipesThatAreNotYetQueued()
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C");
        fabricator.Queued.Remove("C");

        priority.SetDisplayedOrder(fabricator, new List<string> { "C", "A", "B" });

        Assert.Equal(new[] { "A", "B" }, Ordered(priority, fabricator));
        fabricator.Queued.Add("C");
        Assert.Equal(new[] { "C", "A", "B" }, Ordered(priority, fabricator));
        Assert.Equal(1, fabricator.DirtyCount);
    }

    [Fact]
    public void ReorderingNativeEntriesKeepsHiddenRecipesInTheirPrioritySlots()
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "hidden", "B1", "B2");

        priority.SetDisplayedOrder(fabricator, new List<string> { "B1", "B2", "A" });

        Assert.Equal(new[] { "B1", "hidden", "B2", "A" }, Ordered(priority, fabricator));
    }

    [Theory]
    [InlineData("C,A,B", "C,A,B", "C")]
    [InlineData("C,A,B", "A,B", "A")]
    [InlineData("C,A,B", "B", "B")]
    [InlineData("C,A,B", "", "C")]
    [InlineData("A,B", "A,B", "A")]
    [InlineData("", "C", "")]
    public void DeliveriesGoToHighestRankedRecipeWithFetchableIngredients(string open, string fetchable,
        string expected)
    {
        (RecipePriority priority, ComplexFabricator fabricator) = Create("A", "B", "C");
        priority.Move(fabricator, "C", 0);
        var openIds = new HashSet<string>(open.Split(',', StringSplitOptions.RemoveEmptyEntries));
        var fetchableIds = new HashSet<string>(fetchable.Split(',', StringSplitOptions.RemoveEmptyEntries));

        int target = priority.ChooseFetchTarget(fabricator.Recipes, (openIds, fetchableIds),
            (ids, recipe) => ids.openIds.Contains(recipe.id),
            (ids, recipe) => ids.fetchableIds.Contains(recipe.id));

        Assert.Equal(expected, target < 0 ? "" : fabricator.Recipes[target].id);
    }

    private static (RecipePriority, ComplexFabricator) Create(params string[] ids)
    {
        var go = new GameObject();
        RecipePriority priority = go.AddComponent<RecipePriority>();
        ComplexFabricator fabricator = go.AddComponent<ComplexFabricator>();
        foreach (string id in ids)
        {
            fabricator.Recipes.Add(new ComplexRecipe { id = id });
            fabricator.Queued.Add(id);
        }
        return (priority, fabricator);
    }

    private static string[] Ordered(RecipePriority priority, ComplexFabricator fabricator) =>
        priority.QueuedRecipes(fabricator).Select(recipe => recipe.id).ToArray();
}
