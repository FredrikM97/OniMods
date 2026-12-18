using DuplicantPriorityGroups;
using ModTests.Ui;
using UnityEngine;
using UnityEngine.UI;
using Xunit;

[Trait("Category", "UiPreview")]
public sealed class PriorityGroupsPreviewTests : IDisposable
{
    private static readonly string[] Chores =
        { "Digging", "Supplying", "Storing", "Cooking", "Farming", "Ranching", "Researching" };
    private readonly PriorityScreenScenario scenario = new(Chores);
    private readonly WorldContainer planet;
    private readonly WorldContainer rocket;
    private UiNode rendered;

    public PriorityGroupsPreviewTests()
    {
        planet = World("Terra", "planet");
        rocket = World("Rocket One", "rocket");
    }

    public void Dispose() => scenario.Dispose();

    [Fact]
    public void GroupsFitInsideTheirRows()
    {
        Member(1, "Ada", "Builders", planet);
        Member(2, "Burt", "Builders", rocket);
        Member(3, "Meep", PriorityGroupState.DefaultId, null);
        PriorityGroup farmers = scenario.Data.State.Create("Farmers",
            new Dictionary<string, int> { ["Farming"] = 5, ["Ranching"] = 4, ["Digging"] = 0 });
        Member(4, "Bubbles", farmers.Id, planet);
        farmers.Collapsed = true;
        scenario.Skills[("Ada", "Build")] = 1;
        scenario.Skills[("Ada", "Clean")] = 0;
        scenario.Skills[("Burt", "Build")] = 0.5f;

        UiReport report = Render("groups", 420);

        Assert.Empty(report.Problems);
        Assert.Empty(report.Notes);
        UiBox header = rendered.Find("ColumnTitles").Box;
        Assert.Equal("cog", rendered.Find("OptionsButton").Icon);
        Assert.True(header.Contains(rendered.Find("OptionsButton").Box));
        Assert.Equal("Everyone", rendered.Find("Names").Find("Label").Text);
        Assert.All(rendered.Find("ColumnTitles").Descendants().Where(node => node.Name == "PrioritizeButton"),
            button => Assert.True(header.Contains(button.Box)));
    }

    [Fact]
    public void LongNamesAreShortenedInsteadOfOverflowing()
    {
        PriorityGroup group = scenario.Data.State.Create("Builders with a very long group name",
            new Dictionary<string, int> { ["Build"] = 5 });
        Member(1, "A duplicant with a very long name", group.Id, rocket);

        UiReport report = Render("long-names", 300);

        Assert.Empty(report.Problems);
        Assert.Contains(report.Notes, note => note.Contains("GroupName/Text", StringComparison.Ordinal));
        Assert.Contains(report.Notes, note => note.Contains("/Names", StringComparison.Ordinal));
    }

    [Fact]
    public void CrowdedListScrollsWithoutOverlappingRows()
    {
        for (int i = 1; i <= 12; i++)
            Member(i, "Duplicant " + i, i % 2 == 0 ? "Builders" : PriorityGroupState.DefaultId,
                i % 3 == 0 ? rocket : planet);

        UiReport report = Render("crowded", 260);

        Assert.Empty(report.Problems);
    }

    [Fact]
    public void ExpandedWindowFitsItsRowsAndToolbar()
    {
        AddMixedGroups();
        RectTransform window = scenario.Screen.gameObject.transform;
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 830);
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 40 + 56 + 420);
        RectTransform scroll = scenario.Scroll.gameObject.transform;
        scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 420);
        GameObject titleBar = scenario.Screen.CloseButton.transform.parent.gameObject;
        PriorityScreenScenario.Click(titleBar, "ExpandPriorities");
        float listHeight = scroll.gameObject.GetComponent<LayoutElement>().preferredHeight;

        UiReport report = Render("expanded", listHeight);

        Assert.Empty(report.Problems);
        Assert.Equal(window.rect.height, rendered.Box.Height, 1);
        Assert.Equal("Restore Size", rendered.Find("ExpandPriorities").Find("Text").Text);
    }

    [Fact]
    public void CollapsedGroupsKeepTheirHeadersInside()
    {
        AddMixedGroups();
        foreach (PriorityGroup group in scenario.Data.State.Groups)
            group.Collapsed = true;

        UiReport report = Render("collapsed", 300);

        Assert.Empty(report.Problems);
        Assert.DoesNotContain(rendered.Find("List").Children, row => row.Fill == "#fafafa");
    }

    private void AddMixedGroups()
    {
        PriorityGroup farmers = scenario.Data.State.Create("Farmers",
            new Dictionary<string, int> { ["Farming"] = 5, ["Digging"] = 0 });
        Member(1, "Ada", "Builders", planet);
        Member(2, "Burt", "Builders", rocket);
        Member(3, "Meep", PriorityGroupState.DefaultId, null);
        Member(4, "Bubbles", farmers.Id, planet);
        Member(5, "Stinky", farmers.Id, rocket);
    }

    private UiReport Render(string name, float listHeight)
    {
        scenario.Owner.Arrange(null, false);
        scenario.Owner.RefreshLocations();
        rendered = PriorityPreview.Screen(scenario, listHeight);
        UiReport report = UiPreview.Layout(rendered);
        UiPreview.Save("DuplicantPriorityGroups", name, rendered, report);
        return report;
    }

    private void Member(int id, string name, string groupId, WorldContainer world)
    {
        var member = scenario.AddMember(id, name);
        if (world != null)
            WorldExtensions.Worlds[member.Minion.gameObject] = world;
        scenario.Owner.AssignMember(member.Proxy, groupId);
    }

    private static WorldContainer World(string name, string icon)
    {
        var go = new GameObject(name);
        WorldContainer world = go.AddComponent<WorldContainer>();
        ClusterGridEntity entity = go.AddComponent<ClusterGridEntity>();
        entity.Name = name;
        entity.Icon = new Sprite { name = icon };
        return world;
    }
}

public sealed class UiPreviewTests
{
    [Fact]
    public void ReportsChildrenThatDoNotFitTheirRow()
    {
        var row = new UiNode("Row") { Flow = UiFlow.Row, MinWidth = 40, PreferredWidth = 40 };
        row.Add(new UiNode("Wide").Size(60, 10));

        UiReport report = UiPreview.Layout(row);

        Assert.Equal(new[] { "Row/Wide sticks out of Row." }, report.Problems);
    }

    [Fact]
    public void ReportsOverlappingPinnedChildren()
    {
        var cell = new UiNode("Cell").Size(30, 20);
        cell.Add(new UiNode("Button") { IgnoreLayout = true, AnchorX = 0 }.Size(20, 20),
            new UiNode("Icon") { IgnoreLayout = true, AnchorX = 1 }.Size(20, 20));

        UiReport report = UiPreview.Layout(cell);

        Assert.Equal(new[] { "Cell/Button overlaps Icon." }, report.Problems);
    }

    [Fact]
    public void AllowsPinnedOverlaysOnLaidOutChildren()
    {
        var row = new UiNode("Row") { Flow = UiFlow.Row }.Size(60, 20);
        row.Add(new UiNode("Name").Size(60, 20),
            new UiNode("Portrait") { IgnoreLayout = true, AnchorX = 0 }.Size(20, 20));

        UiReport report = UiPreview.Layout(row);

        Assert.Empty(report.Problems);
    }

    [Fact]
    public void ShortensEllipsisTextButFlagsClippedText()
    {
        var row = new UiNode("Row") { Flow = UiFlow.Row, MinWidth = 50, PreferredWidth = 50 };
        row.Add(new UiNode("Name") { Text = "A very long name", Ellipsis = true, FlexibleWidth = 1 },
            new UiNode("Label") { Text = "Overflowing label", MinWidth = 0, PreferredWidth = 0 });

        UiReport report = UiPreview.Layout(row);

        Assert.Single(report.Notes);
        Assert.Equal(new[] { "Row/Label text is wider than its box." }, report.Problems);
    }
}
