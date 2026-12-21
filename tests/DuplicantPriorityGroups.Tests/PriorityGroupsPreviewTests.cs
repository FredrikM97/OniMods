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

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void GroupPrioritiesStayUnderTheirNativeColumns(bool collapsed, float spacing)
    {
        AddMixedGroups();
        scenario.SetNativeSpacing(spacing);
        foreach (PriorityGroup group in scenario.Data.State.Groups)
            group.Collapsed = collapsed;
        scenario.SetNativeColumnWidth("Names", 160);

        UiReport report = Render(collapsed ? "aligned-collapsed" : "aligned-expanded", 420);

        Assert.Empty(report.Problems);
        UiNode titles = rendered.Find("ColumnTitles");
        foreach (PriorityGroup group in scenario.Data.State.Groups)
            foreach (KeyValuePair<string, TableColumn> column in scenario.Columns)
            {
                if (column.Value is not PrioritizationGroupTableColumn)
                    continue;
                UiBox title = titles.Find(column.Key).Box;
                UiBox priority = rendered.Find("PriorityGroup_" + PriorityScreenScenario.HeaderKey(group.Id))
                    .Find(column.Key).Box;
                Assert.Equal(title.X + title.Width / 2, priority.X + priority.Width / 2, 2);
            }
        foreach (UiNode member in rendered.Find("List").Children.Where(row => row.Fill == "#ffffff"))
            foreach (KeyValuePair<string, TableColumn> column in scenario.Columns)
                if (column.Value is PrioritizationGroupTableColumn)
                {
                    UiBox title = titles.Find(column.Key).Box;
                    UiBox priority = member.Find(column.Key).Box;
                    Assert.Equal(title.X + title.Width / 2, priority.X + priority.Width / 2, 2);
                }
    }

    [Fact]
    public void NewGroupIsEditedInsideItsOwnRow()
    {
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");

        UiReport report = Render("inline-create", 300);

        Assert.Empty(report.Problems);
        Assert.Null(PeterHan.PLib.UI.PDialog.Active);
        Assert.Equal("New Group", rendered.Find("RenameGroup").Text);
    }

    [Fact]
    public void DeleteConfirmationDialogFitsAndExplainsWhatHappens()
    {
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Header("Builders"), "DeleteGroup");
        rendered = PriorityPreview.DeleteConfirmation(PeterHan.PLib.UI.PDialog.Active);
        UiReport report = UiPreview.Layout(rendered);

        Assert.Empty(report.Problems);
        Assert.Equal(PriorityGroupsScreen.DeleteConfirmationTitle, rendered.Find("DialogTitle").Text);
        Assert.Equal(UiTypography.TitleSize, rendered.Find("DialogTitle").FontSize);
        Assert.Contains("Builders", rendered.Find("DeleteGroupMessage").Text);
        Assert.Contains("Default", rendered.Find("DeleteGroupMessage").Text);
        Assert.Equal(UiTypography.BodySize, rendered.Find("DeleteGroupMessage").FontSize);
        Assert.Equal("Cancel", rendered.Find("CancelButton").Text);
        Assert.Equal("Delete", rendered.Find("DeleteButton").Text);
        Assert.Equal(rendered.Find("DialogBody").Fill, rendered.Find("CancelButton").Fill);
        Assert.NotEqual(rendered.Find("CancelButton").Fill, rendered.Find("DeleteButton").Fill);
        UiPreview.Save("DuplicantPriorityGroups", "delete-confirmation", rendered, report);
    }

    [Theory]
    [InlineData(1710, 1358)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 720)]
    public void ExpandedFullChoreTableStaysInsideItsBordersWhileScrolling(int width, int height)
    {
        using var full = new PriorityScreenScenario("Attacking", "Life Support", "Toggling", "Doctoring",
            "Rocketry", "Cooking", "Decorating", "Researching", "Operating", "Farming", "Ranching",
            "Digging", "Supplying", "Storing");
        PriorityGroup test = full.Data.State.Create("Test", new Dictionary<string, int>());
        for (int id = 1; id <= 40; id++)
        {
            var member = full.AddMember(id, "Dupe " + id);
            if (id > 20)
                full.Owner.AssignMember(member.Proxy, test.Id);
        }
        full.CanvasRect.rect = new Rect(0, 0, width, height);
        RectTransform window = full.Screen.gameObject.transform;
        float tableWidth = full.Columns.Values.Sum(column => column.widgets_by_row[full.HeaderRow].transform.rect.width) +
            (full.Columns.Count - 1) * 2;
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, tableWidth);
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 516);
        RectTransform viewport = full.Scroll.gameObject.transform;
        viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(0.5f, 1);
        viewport.anchoredPosition = new Vector2(0, -96);
        viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, tableWidth);
        viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 420);
        var header = (RectTransform)full.Screen.header_content_transform;
        header.anchorMin = Vector2.zero;
        header.anchorMax = Vector2.one;
        header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 56);

        PriorityScreenScenario.Click(full.Screen.gameObject, "ExpandPriorities");

        Assert.Equal(56, header.rect.height, 3);
        Assert.True(full.Scroll.viewport.GetComponent<Mask>().enabled);
        foreach (Vector3 point in new[]
        {
            viewport.TransformPoint(new Vector3(viewport.rect.xMin, viewport.rect.yMin, 0)),
            viewport.TransformPoint(new Vector3(viewport.rect.xMax, viewport.rect.yMax, 0))
        })
        {
            Vector3 local = window.InverseTransformPoint(point);
            Assert.InRange(local.x, window.rect.xMin - 0.01f, window.rect.xMax + 0.01f);
            Assert.InRange(local.y, window.rect.yMin - 0.01f, window.rect.yMax + 0.01f);
        }
        foreach (Vector3 point in new[]
        {
            window.TransformPoint(new Vector3(window.rect.xMin, window.rect.yMin, 0)),
            window.TransformPoint(new Vector3(window.rect.xMax, window.rect.yMax, 0))
        })
        {
            Vector3 local = full.CanvasRect.InverseTransformPoint(point);
            Assert.InRange(local.x, 40 - 0.01f, width - 40 + 0.01f);
            Assert.InRange(local.y, 80 - 0.01f, height - 80 + 0.01f);
        }
        foreach (string position in new[] { "top", "middle", "bottom" })
        {
            full.Owner.Arrange(null, false);
            UiNode preview = PriorityPreview.Screen(full, viewport.rect.height);
            UiNode list = preview.Find("List");
            float overflow = list.Children.Sum(row => Math.Max(row.MinHeight, row.PreferredHeight)) -
                viewport.rect.height;
            list.ScrollOffset = position == "top" ? 0 : position == "middle" ? overflow / 2 : overflow;
            UiReport report = UiPreview.Layout(preview);

            Assert.Empty(report.Problems);
            Assert.DoesNotContain(report.Notes, note => note.Contains("GroupName", StringComparison.Ordinal));
            Assert.True(list.Clip);
            Assert.True(preview.Box.Contains(list.Box));
            Assert.Equal(window.rect.height, preview.Box.Height, 2);
            Assert.Equal(56, preview.Find("ColumnTitles").Box.Height);
            UiPreview.Save("DuplicantPriorityGroups", $"expanded-{width}x{height}-{position}", preview, report);
        }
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
