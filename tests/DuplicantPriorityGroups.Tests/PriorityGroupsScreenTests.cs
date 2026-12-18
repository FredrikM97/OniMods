using DuplicantPriorityGroups;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Xunit;

public sealed class PriorityGroupsScreenTests : IDisposable
{
    private readonly PriorityScreenScenario scenario = new();
    public void Dispose() => scenario.Dispose();

    [Fact]
    public void CreateAndRenameValidateInputWithoutChangingMembership()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");
        PriorityGroup group = scenario.Data.State.Groups.Single(group => group.Name == "New Group");
        GameObject header = scenario.Header(group.Id);
        TMP_InputField input = PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        input.SetText("Builders");
        input.onSubmit.Invoke(input.text);
        Assert.Null(PDialog.Active);
        Assert.Contains("already exists", input.GetComponent<ToolTip>().Text);
        input.SetText("Operators");
        input.onSubmit.Invoke(input.text);
        Assert.Equal("Operators", group.Name);
        Assert.Equal(3, group.Priorities["Build"]);
        scenario.Owner.AssignMember(member.Proxy, group.Id);

        PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>().DoubleClick();
        Assert.Null(PDialog.Active);
        TMP_InputField renameInput =
            PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        renameInput.SetText("Engineers");
        renameInput.onSubmit.Invoke(renameInput.text);

        Assert.Equal(group.Id, scenario.Data.State.GroupFor(1));
        Assert.Contains("Engineers", header.GetComponent<ToolTip>().Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DoubleClickingGroupNameRenamesWithoutCollapsingItsMembers(bool expanded)
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        if (expanded)
            PriorityScreenScenario.Click(scenario.Screen.gameObject, "ExpandPriorities");
        GameObject header = scenario.Header("Builders");
        KButton name = PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>();
        Assert.DoesNotContain(header.Descendants<Transform>(), child => child.gameObject.name == "RenameGroup");

        name.Click();
        name.DoubleClick();

        Assert.Null(PDialog.Active);
        Assert.NotNull(PriorityScreenScenario.Find(header, "RenameGroup"));
        Assert.False(scenario.Builders.Collapsed);
        Assert.True(member.Row.gameObject.activeSelf);
        TMP_InputField input = PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        Assert.Same(name.transform.parent, input.transform.parent);
        Assert.False(name.gameObject.activeSelf);
        Assert.Equal("Builders", input.text);
        input.SetText("Engineers");
        input.onSubmit.Invoke(input.text);
        Assert.True(name.gameObject.activeSelf);
        Assert.Equal("Engineers", name.GetComponentInChildren<TMP_Text>().text);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(5, member.Consumer.Priorities["Build"]);
    }

    [Fact]
    public void CollapsedDefaultGroupCanBeRenamedWithoutExpandingOrOfferingDeletion()
    {
        scenario.Data.State.CollapsedDefaults.Add(0);
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header(PriorityGroupState.DefaultId);
        Assert.DoesNotContain(header.Descendants<Transform>(), child => child.gameObject.name == "DeleteGroup");
        KButton name = PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>();

        name.Click();
        name.DoubleClick();

        Assert.Null(PDialog.Active);
        Assert.NotNull(PriorityScreenScenario.Find(header, "RenameGroup"));
        Assert.Contains(0, scenario.Data.State.CollapsedDefaults);
    }

    [Fact]
    public void EveryGroupHasASmallGapAboveIt()
    {
        PriorityGroup farmers = scenario.Data.State.Create("Farmers", new Dictionary<string, int>());
        foreach (PriorityGroup group in scenario.Data.State.Groups)
            group.Collapsed = true;

        scenario.Owner.Arrange(null, false);

        Assert.Equal(new[]
            {
                "NewDuplicants", "PriorityGroupGap_default@0", "PriorityGroup_default@0",
                "PriorityGroupGap_Builders", "PriorityGroup_Builders",
                "PriorityGroupGap_" + farmers.Id, "PriorityGroup_" + farmers.Id
            },
            scenario.Screen.scroll_content_transform.Children
                .Where(child => child.gameObject.activeSelf).Select(child => child.gameObject.name));
        LayoutElement gap = scenario.Screen.scroll_content_transform
            .Find("PriorityGroupGap_Builders").gameObject.GetComponent<LayoutElement>();
        Assert.Equal(PriorityGroupsScreen.GroupGap, gap.preferredHeight);

        scenario.Data.State.Delete(farmers.Id);
        scenario.Owner.Arrange(null, false);

        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroupGap_" + farmers.Id));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("close")]
    public void CancellingDeletionKeepsTheGroupAndItsMembers(string action)
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        member.Consumer.SetPersonalPriority(scenario.Build, 2);
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        GameObject delete = PriorityScreenScenario.Find(header, "DeleteGroup");
        KButton collapse = PriorityScreenScenario.Find(header, "CollapseGroup").GetComponent<KButton>();
        Assert.Equal(0f, delete.GetComponent<Image>().color.a);
        Assert.Equal(collapse.fgImage.color, delete.GetComponent<KButton>().fgImage.color);

        delete.GetComponent<KButton>().Click();

        GameObject dialog = PDialog.Active;
        Assert.NotNull(dialog);
        Assert.Contains("\"Builders\"", PriorityScreenScenario.Find(dialog, "DeleteGroupMessage")
            .GetComponent<TMP_Text>().text);
        Assert.Contains(scenario.Builders, scenario.Data.State.Groups);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        if (action == "close")
            dialog.GetComponent<KScreen>().Deactivate();
        else
            PriorityScreenScenario.Click(dialog, action);

        Assert.Null(PDialog.Active);
        Assert.Contains(scenario.Builders, scenario.Data.State.Groups);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(2, member.Consumer.Priorities["Build"]);
        Assert.Same(header, scenario.Header("Builders"));
    }

    [Fact]
    public void AssignmentAppliesPresetAndSameGroupDoesNotRefreshOrResetOverrides()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(5, member.Consumer.Priorities["Build"]);
        Assert.Equal(1, member.Consumer.Priorities["Clean"]);
        Assert.Null(PDialog.Active);
        member.Consumer.SetPersonalPriority(scenario.Build, 2);
        scenario.PriorityLoads = 0;
        scenario.NameLoads = 0;

        scenario.Owner.AssignMember(member.Proxy, "Builders");

        Assert.Equal(2, member.Consumer.Priorities["Build"]);
        Assert.Equal(0, scenario.PriorityLoads);
        Assert.Equal(0, scenario.NameLoads);
    }

    [Fact]
    public void GroupPriorityEditRedrawsOnlyThatChoreForItsMembersAndClicksLikeTheGame()
    {
        var member = scenario.AddMember(1);
        scenario.AddMember(2);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        scenario.PriorityLoads = 0;
        int moves = member.Row.transform.SiblingMoves;
        OptionSelector build = PriorityScreenScenario.Find(scenario.Header("Builders"), "Build")
            .GetComponent<OptionSelector>();

        build.OnChangePriority(null, -1);
        build.OnChangePriority(null, 1);

        Assert.Equal(2, scenario.PriorityLoads);
        Assert.Equal("5", scenario.Columns["Build"].widgets_by_row[member.Row].GetComponent<TMP_Text>().text);
        Assert.Equal(moves, member.Row.transform.SiblingMoves);
        Assert.Equal(new[] { "HUD_Click_Deselect", "HUD_Click" }, KMonoBehaviour.PlayedSounds);
    }

    [Fact]
    public void TimedRefreshOnlyRedrawsGroupCellsThatChanged()
    {
        scenario.Owner.Arrange(null, false);
        OptionSelector build = PriorityScreenScenario.Find(scenario.Header("Builders"), "Build")
            .GetComponent<OptionSelector>();
        OptionSelector clean = PriorityScreenScenario.Find(scenario.Header("Builders"), "Clean")
            .GetComponent<OptionSelector>();
        OptionSelector.DisplayOptionInfo cleanShown = clean.Display;
        OptionSelector.DisplayOptionInfo buildShown = build.Display;

        scenario.Owner.RefreshLocations();
        Assert.Same(buildShown, build.Display);
        scenario.Builders.Priorities["Build"] = 2;
        scenario.Owner.RefreshLocations();

        Assert.NotSame(buildShown, build.Display);
        Assert.Same(JobsTableScreen.priorityInfo[2].sprite, build.Display.fgOptions[build.Display.fgIndex]);
        Assert.Same(cleanShown, clean.Display);
    }

    [Fact]
    public void ArrangeLeavesRowsInPlaceWhenOrderIsUnchanged()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        int moves = member.Row.transform.SiblingMoves;

        scenario.Owner.Arrange(null, false);

        Assert.Equal(moves, member.Row.transform.SiblingMoves);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        Assert.True(member.Row.transform.SiblingMoves > moves);
        Assert.True(member.Row.transform.GetSiblingIndex() > scenario.Header("Builders").transform.GetSiblingIndex());
    }

    [Fact]
    public void ArrangeChecksSortedRowsWithoutSortingThemAgain()
    {
        scenario.AddMember(1, "Ada");
        scenario.AddMember(2, "Burt");
        scenario.AddMember(3, "Camille");
        int comparisons = 0;
        Comparison<IAssignableIdentity> sort = (left, right) =>
        {
            comparisons++;
            return string.CompareOrdinal(left.GetProperName(), right.GetProperName());
        };
        scenario.Owner.Arrange(sort, false);
        comparisons = 0;

        scenario.Owner.Arrange(sort, false);

        Assert.Equal(2, comparisons);
    }

    [Fact]
    public void GroupPresetButtonsEditOnlyTheirOwnChoreAndDoNotRefreshNameTooltips()
    {
        var first = scenario.AddMember(1, "Ada");
        var second = scenario.AddMember(2, "Burt");
        var unrelated = scenario.AddMember(3, "Camille");
        scenario.Owner.AssignMember(first.Proxy, "Builders");
        scenario.Owner.AssignMember(second.Proxy, "Builders");
        first.Consumer.SetPersonalPriority(scenario.Clean, 4);
        second.Consumer.SetPersonalPriority(scenario.Clean, 3);
        scenario.NameLoads = 0;
        OptionSelector build = PriorityScreenScenario.Find(scenario.Header("Builders"), "Build")
            .GetComponent<OptionSelector>();
        build.OnChangePriority(null, -1);

        Assert.Equal(4, first.Consumer.Priorities["Build"]);
        Assert.Equal(4, second.Consumer.Priorities["Build"]);
        Assert.Equal(4, first.Consumer.Priorities["Clean"]);
        Assert.Equal(3, second.Consumer.Priorities["Clean"]);
        Assert.Empty(unrelated.Consumer.Priorities);
        PriorityScreenScenario.Find(scenario.Header("Builders"), "Clean")
            .GetComponent<OptionSelector>().OnChangePriority(null, 1);
        Assert.Equal(2, first.Consumer.Priorities["Clean"]);
        Assert.Equal(2, second.Consumer.Priorities["Clean"]);
        Assert.Equal(0, scenario.NameLoads);
        Assert.Null(PDialog.Active);
        Assert.Same(JobsTableScreen.priorityInfo[4].sprite, build.Display.fgOptions[build.Display.fgIndex]);
    }

    [Fact]
    public void LocationRefreshHandlesRowsHiddenByACollapsedGroup()
    {
        var ada = scenario.AddMember(2, "Ada");
        scenario.Owner.AssignMember(ada.Proxy, "Builders");
        PriorityScreenScenario.Click(scenario.Header("Builders"), "CollapseGroup");
        Assert.False(ada.Row.gameObject.activeSelf);

        Assert.Null(Record.Exception(() => scenario.Owner.RefreshLocations()));
        Assert.Equal(2, scenario.Owner.MemberId(ada.Row));
    }

    [Fact]
    public void CollapsingSortingAndDeletingKeepRowsInTheirGroups()
    {
        var burt = scenario.AddMember(1, "Burt");
        var ada = scenario.AddMember(2, "Ada");
        var camille = scenario.AddMember(3, "Camille");
        scenario.Owner.AssignMember(burt.Proxy, "Builders");
        scenario.Owner.AssignMember(ada.Proxy, "Builders");
        PriorityScreenScenario.Click(scenario.Header("Builders"), "CollapseGroup");
        Assert.False(ada.Row.gameObject.activeSelf);
        Assert.False(burt.Row.gameObject.activeSelf);
        Assert.True(camille.Row.gameObject.activeSelf);
        Assert.True(scenario.DefaultRow.gameObject.activeSelf);
        Assert.Equal(0f, PriorityScreenScenario.Find(scenario.Header("Builders"), "CollapseGroup")
            .GetComponent<KButton>().fgImage.transform.localEulerAngles.z);
        Assert.Equal(-90f, PriorityScreenScenario.Find(scenario.Header(PriorityGroupState.DefaultId), "CollapseGroup")
            .GetComponent<KButton>().fgImage.transform.localEulerAngles.z);
        scenario.Owner.Arrange((a, b) => string.CompareOrdinal(a.GetProperName(), b.GetProperName()), true);
        Assert.True(burt.Row.transform.GetSiblingIndex() < ada.Row.transform.GetSiblingIndex());
        PriorityScreenScenario.Click(scenario.Header("Builders"), "CollapseGroup");
        Assert.True(ada.Row.gameObject.activeSelf);
        burt.Consumer.SetPersonalPriority(scenario.Build, 2);
        PriorityScreenScenario.Click(scenario.Header("Builders"), "DeleteGroup");
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));

        PriorityScreenScenario.Click(PDialog.Active, "confirm");

        Assert.Null(PDialog.Active);
        Assert.DoesNotContain(scenario.Builders, scenario.Data.State.Groups);
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(2));
        Assert.Equal(2, burt.Consumer.Priorities["Build"]);
        Assert.Equal(5, ada.Consumer.Priorities["Build"]);
        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroup_Builders"));
        Assert.Equal(3, scenario.Screen.all_sortable_rows.Count);
    }

    [Fact]
    public void HiddenScreenSkipsTimedRefreshAndVisibleScreenShowsRenamedGroupInPresetTips()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        ToolTip tooltip = PriorityScreenScenario.Find(scenario.Header("Builders"), "Build").GetComponent<ToolTip>();
        scenario.Data.State.Rename("Builders", "Engineers");
        scenario.Screen.Visible = false;
        Time.unscaledTime = 10;

        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");

        Assert.StartsWith("Builders:", tooltip.Text);
        scenario.Screen.Visible = true;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.StartsWith("Engineers:", tooltip.Text);
        scenario.Data.State.Rename("Builders", "Operators");
        Time.unscaledTime = 10.99f;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.StartsWith("Engineers:", tooltip.Text);
        Time.unscaledTime = 11;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.StartsWith("Operators:", tooltip.Text);
        string unchanged = tooltip.Text;
        Time.unscaledTime = 12;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Same(unchanged, tooltip.Text);
    }

    [Fact]
    public void BaseGameKeepsTravellersTogetherWithoutAwayBadgesOrDividers()
    {
        var ada = scenario.AddMember(1, "Ada");
        var burt = scenario.AddMember(2, "Burt");
        scenario.Owner.AssignMember(ada.Proxy, "Builders");
        scenario.Owner.AssignMember(burt.Proxy, "Builders");
        var planet = new GameObject("Planet");
        WorldContainer terra = planet.AddComponent<WorldContainer>();
        planet.AddComponent<ClusterGridEntity>().Name = "Terra";
        var rocket = new GameObject("Rocket");
        WorldContainer capsule = rocket.AddComponent<WorldContainer>();
        capsule.id = 1;
        rocket.AddComponent<ClusterGridEntity>().Name = "Rocket One";
        WorldExtensions.Worlds[ada.Minion.gameObject] = terra;
        WorldExtensions.Worlds[burt.Minion.gameObject] = capsule;
        scenario.Screen.worldDividers.Add(0, new GameObject("PlanetDivider"));
        scenario.Screen.worldDividers.Add(1, new GameObject("RocketDivider"));
        scenario.Owner.Arrange(null, false);
        scenario.Owner.RefreshLocations();

        Assert.All(scenario.Screen.worldDividers.Values, divider => Assert.False(divider.activeSelf));
        Assert.False(AwayIcon(ada.Row).activeSelf);
        Assert.False(AwayIcon(burt.Row).activeSelf);
        int position = ada.Row.transform.GetSiblingIndex();
        Assert.True(scenario.Header("Builders").transform.GetSiblingIndex() < position);
        Assert.Equal(position + 1, burt.Row.transform.GetSiblingIndex());

        WorldExtensions.Worlds[ada.Minion.gameObject] = capsule;
        scenario.Owner.RefreshLocations();

        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(position, ada.Row.transform.GetSiblingIndex());
        Assert.False(AwayIcon(ada.Row).activeSelf);
    }

    [Fact]
    public void DefaultHeaderHasNoPresetsAndTheNewDuplicantsRowStaysVisible()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header(PriorityGroupState.DefaultId);

        Assert.True(scenario.DefaultRow.gameObject.activeSelf);
        Assert.True(scenario.DefaultRow.transform.GetSiblingIndex() < header.transform.GetSiblingIndex());
        Assert.Equal("Default", PriorityScreenScenario.Find(header, "GroupName").GetComponentInChildren<TMP_Text>().text);
        Assert.Contains("keep their current priorities", header.GetComponent<ToolTip>().Text);
        foreach (string column in new[] { "Build", "Clean", "prioritize_row" })
        {
            GameObject cell = header.transform.Find(column).gameObject;
            Assert.Null(cell.GetComponent<OptionSelector>());
            Assert.Empty(cell.Descendants<KButton>());
            Assert.Equal(PriorityScreenScenario.PriorityWidth, cell.GetComponent<LayoutElement>().preferredWidth);
        }
        Assert.Equal(new[] { "Portrait", "Names", "Build", "Clean", "prioritize_row" }, scenario.Columns.Keys);
        Assert.Equal(PriorityScreenScenario.NamesWidth,
            scenario.Columns["Names"].widgets_by_row[member.Row].transform.rect.width);
        Assert.Equal(PriorityScreenScenario.NamesWidth,
            header.transform.Find("Names").GetComponent<LayoutElement>().preferredWidth);
    }
    [Fact]
    public void GroupRowUsesNormalColumnOrderAndWidthsWithoutPriorityDialog()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        Assert.Equal(new[] { "Portrait", "Names", "Build", "Clean", "prioritize_row", "SelectMinion" },
            header.transform.Children.Select(child => child.gameObject.name));
        foreach (KeyValuePair<string, TableColumn> column in scenario.Columns)
            Assert.Equal(column.Value.widgets_by_row[scenario.HeaderRow].transform.rect.width,
                header.transform.Find(column.Key).GetComponent<LayoutElement>().preferredWidth);
        Assert.Equal(scenario.HeaderRow.GetComponent<HorizontalLayoutGroup>().spacing,
            header.GetComponent<HorizontalLayoutGroup>().spacing);
        Assert.False(header.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth);
        Assert.True(scenario.DefaultRow.gameObject.activeSelf);
        PriorityGroup cooks = scenario.Data.State.Create("Cooks", new Dictionary<string, int>());
        scenario.Owner.Arrange(null, false);
        GameObject later = scenario.Header(cooks.Id);
        Assert.Equal(PriorityScreenScenario.NamesWidth,
            later.transform.Find("Names").GetComponent<LayoutElement>().preferredWidth);
        Assert.Equal(PriorityGroupsScreen.GroupRowColor, header.GetComponent<UnityEngine.UI.Graphic>().color);
        KImage rowBackground = header.GetComponent<KImage>();
        Assert.Null(rowBackground.sprite);
        Assert.Equal(PriorityGroupsScreen.GroupRowColor, rowBackground.colorStyleSetting.inactiveColor);
        Assert.Equal(PriorityGroupsScreen.GroupRowColor, rowBackground.colorStyleSetting.hoverColor);
        Assert.NotNull(scenario.Scroll.viewport.GetComponent<RectMask2D>());
        Mask stencil = scenario.Scroll.viewport.GetComponent<Mask>();
        Assert.NotNull(stencil);
        Assert.True(stencil.enabled);
        Assert.False(stencil.showMaskGraphic);
        Assert.True(scenario.Scroll.viewport.GetComponent<Image>().enabled);

        PriorityScreenScenario.Find(header, "Build").GetComponent<OptionSelector>().OnChangePriority(null, 1);

        Assert.Null(PDialog.Active);
        Assert.Equal(0, scenario.Builders.Priorities["Build"]);
    }

    [Theory]
    [InlineData("UpButton", 5, 1, 5, 2)]
    [InlineData("DownButton", 4, 0, 3, 0)]
    public void GroupRowArrowsUseNativeControlsAndClampAllChoresForTheirOwnMembers(
        string button, int build, int clean, int expectedBuild, int expectedClean)
    {
        scenario.Builders.Priorities["Build"] = build;
        scenario.Builders.Priorities["Clean"] = clean;
        var first = scenario.AddMember(1);
        var second = scenario.AddMember(2);
        var unrelated = scenario.AddMember(3);
        scenario.Owner.AssignMember(first.Proxy, "Builders");
        scenario.Owner.AssignMember(second.Proxy, "Builders");
        GameObject controls = PriorityScreenScenario.Find(scenario.Header("Builders"), "prioritize_row");

        PriorityScreenScenario.Click(controls, button);

        Assert.Equal(expectedBuild, scenario.Builders.Priorities["Build"]);
        Assert.Equal(expectedClean, scenario.Builders.Priorities["Clean"]);
        Assert.Equal(expectedBuild, first.Consumer.Priorities["Build"]);
        Assert.Equal(expectedClean, first.Consumer.Priorities["Clean"]);
        Assert.Equal(expectedBuild, second.Consumer.Priorities["Build"]);
        Assert.Equal(expectedClean, second.Consumer.Priorities["Clean"]);
        Assert.Empty(unrelated.Consumer.Priorities);
        Assert.Single(KMonoBehaviour.PlayedSounds);
        Assert.Null(PDialog.Active);
    }

    [Fact]
    public void SpacedOutListsGroupsByPlanetAndUngroupedDuplicantsWhereTheyAre()
    {
        WorldContainer terra = scenario.AddWorld(1, "Terra");
        WorldContainer moonlet = scenario.AddWorld(2, "Moonlet");
        var ada = scenario.AddMember(1, "Ada");
        var burt = scenario.AddMember(2, "Burt");
        WorldExtensions.Worlds[ada.Minion.gameObject] = terra;
        WorldExtensions.Worlds[burt.Minion.gameObject] = moonlet;
        scenario.Owner.AssignMember(ada.Proxy, "Builders");
        scenario.Owner.RefreshLocations();
        GameObject terraDivider = scenario.Screen.worldDividers[1];
        GameObject moonDivider = scenario.Screen.worldDividers[2];
        GameObject terraDefault = scenario.Header(PriorityGroupState.DefaultId, 1);
        GameObject moonDefault = scenario.Header(PriorityGroupState.DefaultId, 2);
        GameObject builders = scenario.Header("Builders");

        Assert.Equal(1, scenario.Builders.WorldId);
        AssertOrder(terraDivider, terraDefault, builders, ada.Row.gameObject, moonDivider, moonDefault,
            burt.Row.gameObject);
        Assert.True(terraDivider.activeSelf);
        Assert.True(moonDivider.activeSelf);
        Assert.False(PriorityScreenScenario.Find(terraDivider, "NobodyRow").activeSelf);
        Assert.False(PriorityScreenScenario.Find(moonDivider, "NobodyRow").activeSelf);
        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroup_default@255"));
        Assert.False(AwayIcon(ada.Row).activeSelf);
        Assert.False(AwayIcon(burt.Row).activeSelf);
        int position = ada.Row.transform.GetSiblingIndex();

        WorldExtensions.Worlds[ada.Minion.gameObject] = moonlet;
        scenario.Owner.RefreshLocations();

        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(position, ada.Row.transform.GetSiblingIndex());
        GameObject away = AwayIcon(ada.Row);
        Assert.True(away.activeSelf);
        Assert.Equal("Away from this planet.\nCurrently on: Moonlet", away.GetComponent<ToolTip>().Text);
        Assert.Same(moonlet.GetComponent<ClusterGridEntity>().Icon, away.GetComponent<Image>().sprite);
        Assert.Equal(PriorityGroupsScreen.AwayIconSize, away.transform.sizeDelta.x);
        Assert.Equal(new Vector2(1, 0), away.transform.anchorMin);

        WorldExtensions.Worlds[burt.Minion.gameObject] = terra;
        scenario.Owner.RefreshLocations();

        AssertOrder(terraDivider, terraDefault, burt.Row.gameObject, builders, ada.Row.gameObject);
        Assert.False(AwayIcon(burt.Row).activeSelf);
        Assert.True(AwayIcon(ada.Row).activeSelf);
        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroup_default@2"));
        Assert.False(moonDivider.activeSelf);
    }

    [Fact]
    public void SpacedOutPlacesOlderGroupsOnTheFirstPlanetAndShowsItsEmptyNotice()
    {
        scenario.AddWorld(3, "Terra");
        scenario.AddWorld(5, "Moonlet");
        Assert.Equal(PriorityGroupState.NoWorld, scenario.Builders.WorldId);

        scenario.Owner.Arrange(null, false);

        Assert.Equal(3, scenario.Builders.WorldId);
        GameObject terraDivider = scenario.Screen.worldDividers[3];
        AssertOrder(terraDivider, scenario.Header(PriorityGroupState.DefaultId, 3), scenario.Header("Builders"));
        Assert.True(PriorityScreenScenario.Find(terraDivider, "NobodyRow").activeSelf);
        Assert.False(scenario.Screen.worldDividers[5].activeSelf);
        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroup_default@5"));
    }

    [Fact]
    public void ClickingADuplicantOffersMoveHereOnEveryOtherGroup()
    {
        WorldContainer terra = scenario.AddWorld(1, "Terra");
        WorldContainer moonlet = scenario.AddWorld(2, "Moonlet");
        PriorityGroup miners = scenario.Data.State.Create("Miners",
            new Dictionary<string, int> { ["Build"] = 1, ["Clean"] = 2 }, 2);
        var ada = scenario.AddMember(1, "Ada");
        var burt = scenario.AddMember(2, "Burt");
        WorldExtensions.Worlds[ada.Minion.gameObject] = terra;
        WorldExtensions.Worlds[burt.Minion.gameObject] = moonlet;
        scenario.Owner.Arrange(null, false);
        scenario.Owner.RefreshLocations();
        GameObject[] groups = { scenario.Header("Builders"), scenario.Header(miners.Id) };
        GameObject[] defaults =
            { scenario.Header(PriorityGroupState.DefaultId, 1), scenario.Header(PriorityGroupState.DefaultId, 2) };
        KButton name = scenario.MemberDragArea(ada.Row).GetComponent<KButton>();
        GameObject highlight = PriorityScreenScenario.Find(ada.Row.gameObject, "PickHighlight");

        name.Click();

        Assert.Same(ada.Row, scenario.Owner.Picked);
        Assert.True(highlight.activeSelf);
        Assert.All(groups, header =>
        {
            Assert.True(PriorityScreenScenario.MoveShown(header));
            Assert.False(PriorityScreenScenario.Find(header, "DeleteGroup").activeSelf);
        });
        Assert.All(defaults, header => Assert.False(PriorityScreenScenario.MoveShown(header)));
        Assert.Equal("Move Ada to Miners.",
            PriorityScreenScenario.Find(groups[1], "MoveHere").GetComponent<ToolTip>().Text);

        name.Click();

        Assert.Null(scenario.Owner.Picked);
        Assert.False(highlight.activeSelf);
        Assert.All(groups, header =>
        {
            Assert.False(PriorityScreenScenario.MoveShown(header));
            Assert.True(PriorityScreenScenario.Find(header, "DeleteGroup").activeSelf);
        });

        name.Click();
        PriorityScreenScenario.Click(groups[1], "MoveHere");

        Assert.Equal(miners.Id, scenario.Data.State.GroupFor(1));
        Assert.Equal(1, ada.Consumer.Priorities["Build"]);
        Assert.Null(scenario.Owner.Picked);
        Assert.False(highlight.activeSelf);
        Assert.DoesNotContain(groups.Concat(defaults), PriorityScreenScenario.MoveShown);
        AssertOrder(groups[1], ada.Row.gameObject);
        Assert.True(AwayIcon(ada.Row).activeSelf);

        scenario.Owner.TogglePick(ada.Row);

        Assert.False(PriorityScreenScenario.MoveShown(groups[1]));
        Assert.All(defaults.Append(groups[0]), header => Assert.True(PriorityScreenScenario.MoveShown(header)));
        ada.Consumer.SetPersonalPriority(scenario.Clean, 4);
        PriorityScreenScenario.Click(defaults[1], "MoveHere");

        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.Equal(1, ada.Consumer.Priorities["Build"]);
        Assert.Equal(4, ada.Consumer.Priorities["Clean"]);
        AssertOrder(defaults[0], ada.Row.gameObject, groups[0]);
        Assert.False(AwayIcon(ada.Row).activeSelf);
    }

    [Fact]
    public void PickIsClearedWhenHiddenCancelledOrTheRowIsRemoved()
    {
        var ada = scenario.AddMember(1, "Ada");
        scenario.Owner.Arrange(null, false);
        GameObject builders = scenario.Header("Builders");
        GameObject highlight = PriorityScreenScenario.Find(ada.Row.gameObject, "PickHighlight");

        scenario.Owner.TogglePick(ada.Row);
        Assert.True(PriorityScreenScenario.MoveShown(builders));
        Assert.False(PriorityScreenScenario.MoveShown(scenario.Header(PriorityGroupState.DefaultId)));
        PriorityGroupDragVisibility.Prefix(scenario.Screen, false);

        Assert.Null(scenario.Owner.Picked);
        Assert.False(highlight.activeSelf);
        Assert.False(PriorityScreenScenario.MoveShown(builders));

        scenario.Owner.TogglePick(ada.Row);
        scenario.Owner.Pick(null);
        Assert.Null(scenario.Owner.Picked);
        Assert.False(PriorityScreenScenario.MoveShown(builders));

        scenario.Owner.TogglePick(ada.Row);
        scenario.Screen.all_sortable_rows.Remove(ada.Row);
        scenario.Owner.Arrange(null, false);

        Assert.Null(scenario.Owner.Picked);
        Assert.False(PriorityScreenScenario.MoveShown(builders));
    }

    [Fact]
    public void NewGroupsAreCreatedOnThePlanetBeingViewedAndScrolledIntoView()
    {
        scenario.AddWorld(1, "Terra");
        scenario.AddWorld(2, "Moonlet");
        ClusterManager.Instance.activeWorldId = 2;
        scenario.Owner.Arrange(null, false);
        scenario.Scroll.verticalNormalizedPosition = 0.5f;

        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");

        PriorityGroup moonGroup = scenario.Data.State.Groups.Single(group => group.Name == "New Group");
        Assert.Equal(2, moonGroup.WorldId);
        AssertOrder(scenario.Screen.worldDividers[2], scenario.Header(moonGroup.Id));
        Assert.NotNull(PriorityScreenScenario.Find(scenario.Header(moonGroup.Id), "RenameGroup"));
        Assert.Equal(1, scenario.Scroll.verticalNormalizedPosition);

        ClusterManager.Instance.activeWorldId = 1;
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");
        ClusterManager.Instance.activeWorldId = 7;
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");

        Assert.Contains(scenario.Data.State.Groups, group => group.Name == "New Group" && group.WorldId == 1);
        Assert.Contains(scenario.Data.State.Groups, group => group.Name == "New Group 2" && group.WorldId == 1);
        Assert.Null(PDialog.Active);
    }

    [Theory]
    [InlineData(80, 30, 1)]
    [InlineData(400, 0, 1)]
    [InlineData(400, 150, 0.5f)]
    [InlineData(400, 350, 0)]
    public void ScrollPositionShowsTheTopOfTheTarget(float contentHeight, float targetTop, float expected)
    {
        var viewport = new GameObject("Viewport");
        viewport.transform.sizeDelta = new Vector2(100, 100);
        var content = new GameObject("Content");
        content.transform.sizeDelta = new Vector2(100, contentHeight);
        content.transform.pivot = new Vector2(0, 1);
        var target = new GameObject("Target");
        target.transform.SetParent(content.transform, false);
        target.transform.anchorMin = target.transform.anchorMax = target.transform.pivot = new Vector2(0, 1);
        target.transform.sizeDelta = new Vector2(100, 50);
        target.transform.anchoredPosition = new Vector2(0, -targetTop);

        float position = PriorityGroupsScreen.ScrollPositionFor(content.transform, viewport.transform,
            target.transform);

        Assert.Equal(expected, position, 3);
    }

    [Fact]
    public void RenamedRocketUpdatesAwayTooltipWithoutMoving()
    {
        scenario.AddWorld(1, "Terra");
        WorldContainer rocket = scenario.AddWorld(2, "Rocket One");
        var member = scenario.AddMember(1);
        WorldExtensions.Worlds[member.Minion.gameObject] = rocket;
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        scenario.Owner.RefreshLocations();

        rocket.GetComponent<ClusterGridEntity>().Name = "Explorer";
        scenario.Owner.RefreshLocations();

        Assert.Contains("Explorer", AwayIcon(member.Row).GetComponent<ToolTip>().Text);
    }

    private GameObject AwayIcon(TableRow row) =>
        PriorityScreenScenario.Find(scenario.Columns["Portrait"].widgets_by_row[row], "AwayIcon");

    private static void AssertOrder(params GameObject[] rows)
    {
        for (int i = 1; i < rows.Length; i++)
            Assert.True(rows[i - 1].transform.GetSiblingIndex() < rows[i].transform.GetSiblingIndex(),
                rows[i - 1].name + " should come before " + rows[i].name + ".");
    }
    [Fact]
    public void GroupNameTextStretchesAcrossItsCellAfterPLibLocksItsLayout()
    {
        PriorityGroup test = scenario.Data.State.Create("Test", new Dictionary<string, int>());
        scenario.Owner.Arrange(null, false);
        GameObject button = PriorityScreenScenario.Find(scenario.Header("Builders"), "GroupName");
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        RelativeLayoutGroup layout = button.GetComponent<RelativeLayoutGroup>();
        Assert.Same(button.transform, label.transform.parent);
        Assert.Equal(0, layout.LeftEdges[label.gameObject]);
        Assert.Equal(1, layout.RightEdges[label.gameObject]);

        TMP_Text defaultLabel = PriorityScreenScenario.Find(
            scenario.Header(PriorityGroupState.DefaultId), "GroupName").GetComponentInChildren<TMP_Text>();
        TMP_Text testLabel = PriorityScreenScenario.Find(scenario.Header(test.Id), "GroupName")
            .GetComponentInChildren<TMP_Text>();
        Assert.Equal("Default", defaultLabel.text);
        Assert.Equal("Test", testLabel.text);
        Assert.Equal(Vector2.zero, defaultLabel.gameObject.transform.anchorMin);
        Assert.Equal(Vector2.one, defaultLabel.gameObject.transform.anchorMax);
        Assert.Equal(Vector2.one, testLabel.gameObject.transform.anchorMax);
        Assert.Equal(TextWrappingModes.NoWrap, testLabel.textWrappingMode);
    }

    [Fact]
    public void InvalidInlineRenameStaysInTheHeaderWithoutOpeningADialog()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>().DoubleClick();
        TMP_InputField input = PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        input.SetText("Default");

        input.onSubmit.Invoke(input.text);

        Assert.Null(PDialog.Active);
        Assert.Equal("Builders", scenario.Builders.Name);
        Assert.True(PriorityScreenScenario.Find(header, "RenameGroup").activeSelf);
        Assert.Contains("already exists", PriorityScreenScenario.Find(header, "RenameGroup")
            .GetComponent<ToolTip>().Text);
    }

    [Fact]
    public void MembershipChangesKeepTheInlineEditorAndCountFreeLabel()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header(PriorityGroupState.DefaultId);
        GameObject name = PriorityScreenScenario.Find(header, "GroupName");
        name.GetComponent<KButton>().DoubleClick();
        TMP_InputField input = PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        input.SetText("New Name");
        scenario.AddMember(1);

        scenario.Owner.Arrange(null, false);

        Assert.False(name.activeSelf);
        Assert.Equal("Default", name.GetComponentInChildren<TMP_Text>(true).text);
        Assert.Equal("New Name", input.text);
        Assert.Equal("Default", scenario.Data.State.Get(PriorityGroupState.DefaultId).Name);
    }

    [Fact]
    public void CollapsingDefaultIsRememberedPerPlanet()
    {
        WorldContainer terra = scenario.AddWorld(1, "Terra");
        WorldContainer moonlet = scenario.AddWorld(2, "Moonlet");
        var ada = scenario.AddMember(1, "Ada");
        var burt = scenario.AddMember(2, "Burt");
        WorldExtensions.Worlds[ada.Minion.gameObject] = terra;
        WorldExtensions.Worlds[burt.Minion.gameObject] = moonlet;
        scenario.Owner.Arrange(null, false);
        scenario.Owner.RefreshLocations();

        PriorityScreenScenario.Click(scenario.Header(PriorityGroupState.DefaultId, 1), "CollapseGroup");

        Assert.Equal(new[] { 1 }, scenario.Data.State.CollapsedDefaults);
        Assert.False(ada.Row.gameObject.activeSelf);
        Assert.True(burt.Row.gameObject.activeSelf);
        Assert.False(scenario.Data.State.Get(PriorityGroupState.DefaultId).Collapsed);
        Assert.Contains(1, PriorityGroupState.Deserialize(scenario.Data.State.Serialize()).CollapsedDefaults);

        PriorityScreenScenario.Click(scenario.Header(PriorityGroupState.DefaultId, 1), "CollapseGroup");

        Assert.Empty(scenario.Data.State.CollapsedDefaults);
        Assert.True(ada.Row.gameObject.activeSelf);
    }
    [Fact]
    public void DefaultStaysFirstWhenRenamedSortedOrCollapsedRegardlessOfSavedOrder()
    {
        PriorityGroup defaultGroup = scenario.Data.State.Get(PriorityGroupState.DefaultId);
        scenario.Data.State.Rename(defaultGroup.Id, "Zzz");
        scenario.Data.State.Groups.Remove(defaultGroup);
        scenario.Data.State.Groups.Add(defaultGroup);
        PriorityGroup cooks = scenario.Data.State.Create("Cooks", new Dictionary<string, int>());
        var first = scenario.AddMember(1, "Ada");
        var second = scenario.AddMember(2, "Burt");
        var builder = scenario.AddMember(3, "Camille");
        scenario.Owner.AssignMember(builder.Proxy, "Builders");

        scenario.Owner.Arrange((a, b) => string.CompareOrdinal(a.GetProperName(), b.GetProperName()), true);

        GameObject header = scenario.Header(defaultGroup.Id);
        Assert.True(header.transform.GetSiblingIndex() < second.Row.transform.GetSiblingIndex());
        Assert.True(second.Row.transform.GetSiblingIndex() < first.Row.transform.GetSiblingIndex());
        Assert.True(first.Row.transform.GetSiblingIndex() < scenario.Header("Builders").transform.GetSiblingIndex());
        Assert.True(scenario.Header("Builders").transform.GetSiblingIndex() < builder.Row.transform.GetSiblingIndex());
        Assert.True(builder.Row.transform.GetSiblingIndex() < scenario.Header(cooks.Id).transform.GetSiblingIndex());

        PriorityScreenScenario.Click(header, "CollapseGroup");

        Assert.False(first.Row.gameObject.activeSelf);
        Assert.False(second.Row.gameObject.activeSelf);
        Assert.True(header.transform.GetSiblingIndex() < scenario.Header("Builders").transform.GetSiblingIndex());
        Assert.Equal(new[] { "Builders", defaultGroup.Id, cooks.Id },
            scenario.Data.State.Groups.Select(group => group.Id));
    }

    [Fact]
    public void EmptyGroupsRemainAvailableAndNewDuplicantsAppearUnderDefault()
    {
        scenario.Owner.Arrange(null, false);
        Assert.Equal("Builders", PriorityScreenScenario.Find(scenario.Header("Builders"), "GroupName")
            .GetComponentInChildren<TMP_Text>().text);
        Assert.Equal("Default", PriorityScreenScenario.Find(
            scenario.Header(PriorityGroupState.DefaultId), "GroupName").GetComponentInChildren<TMP_Text>().text);
        var member = scenario.AddMember(1);

        scenario.Owner.Arrange(null, false);

        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.True(member.Row.transform.GetSiblingIndex() >
            scenario.Header(PriorityGroupState.DefaultId).transform.GetSiblingIndex());
        Assert.True(member.Row.transform.GetSiblingIndex() < scenario.Header("Builders").transform.GetSiblingIndex());
        Assert.Empty(member.Consumer.Priorities);
    }

    [Fact]
    public void CreatingSeveralGroupsUsesUniqueNamesWithoutPopups()
    {
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");
        PriorityScreenScenario.Click(scenario.Screen.gameObject, "CreateGroup");

        Assert.Null(PDialog.Active);
        Assert.Contains(scenario.Data.State.Groups, group => group.Name == "New Group");
        Assert.Contains(scenario.Data.State.Groups, group => group.Name == "New Group 2");
    }

    [Fact]
    public void NativeColumnResizeRealignsEveryGroupColumnOnlyWhenReported()
    {
        scenario.Owner.Arrange(null, false);
        GameObject names = scenario.Columns["Names"].widgets_by_row[scenario.HeaderRow];
        names.transform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 180);
        scenario.Columns["Build"].widgets_by_row[scenario.HeaderRow].transform
            .SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 72);

        PriorityScreenScenario.Lifecycle(scenario.Owner, "LateUpdate");

        Assert.NotEqual(180, scenario.Header("Builders").transform.Find("Names")
            .GetComponent<LayoutElement>().preferredWidth);

        PriorityScreenScenario.Lifecycle(names.GetComponent<PriorityGroupsScreen.ColumnSizeWatcher>(),
            "OnRectTransformDimensionsChange");
        PriorityScreenScenario.Lifecycle(scenario.Owner, "LateUpdate");

        foreach (PriorityGroup group in scenario.Data.State.Groups)
        {
            GameObject header = scenario.Header(group.Id);
            Assert.Equal(180, header.transform.Find("Names").GetComponent<LayoutElement>().preferredWidth);
            Assert.Equal(72, header.transform.Find("Build").GetComponent<LayoutElement>().preferredWidth);
        }
    }

    [Fact]
    public void NativeSpacingOrPaddingChangeRealignsGroupsWithoutAResize()
    {
        scenario.Owner.Arrange(null, false);
        HorizontalLayoutGroup native = scenario.HeaderRow.GetComponent<HorizontalLayoutGroup>();
        native.spacing = 0;
        native.padding = new RectOffset(7, 11, 0, 0);

        PriorityScreenScenario.Lifecycle(scenario.Owner, "LateUpdate");

        foreach (PriorityGroup group in scenario.Data.State.Groups)
        {
            HorizontalLayoutGroup layout = scenario.Header(group.Id).GetComponent<HorizontalLayoutGroup>();
            Assert.Equal(0, layout.spacing);
            Assert.Equal(7, layout.padding.left);
            Assert.Equal(11, layout.padding.right);
        }

        native.padding.left = 3;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "LateUpdate");

        Assert.Equal(3, scenario.Header("Builders").GetComponent<HorizontalLayoutGroup>().padding.left);
    }

    [Fact]
    public void HidingScreenCancelsInlineRenameWithoutChangingTheGroup()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        GameObject name = PriorityScreenScenario.Find(header, "GroupName");
        name.GetComponent<KButton>().DoubleClick();
        TMP_InputField input = PriorityScreenScenario.Find(header, "RenameGroup").GetComponent<TMP_InputField>();
        input.SetText("Unsaved");

        PriorityGroupDragVisibility.Prefix(scenario.Screen, false);

        Assert.Equal("Builders", scenario.Builders.Name);
        Assert.True(name.activeSelf);
        Assert.DoesNotContain(header.Descendants<Transform>(), child => child.gameObject.name == "RenameGroup");
    }
}
