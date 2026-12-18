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
        GameObject dialog = PDialog.Active;
        TMP_InputField input = PriorityScreenScenario.Find(dialog, "GroupName").GetComponent<TMP_InputField>();
        input.SetText("Builders");
        PriorityScreenScenario.Click(dialog, "SaveName");
        Assert.True(dialog.activeSelf);
        Assert.Contains("already exists", PriorityScreenScenario.Find(dialog, "NameError").GetComponent<TMP_Text>().text);
        input.SetText("Operators");
        PriorityScreenScenario.Click(dialog, "SaveName");
        PriorityGroup group = scenario.Data.State.Groups.Single(group => group.Name == "Operators");
        Assert.False(dialog.activeSelf);
        Assert.Equal(3, group.Priorities["Build"]);
        scenario.Owner.AssignMember(member.Proxy, group.Id);

        PriorityScreenScenario.Find(scenario.Header(group.Id), "GroupName").GetComponent<KButton>().DoubleClick();
        dialog = PDialog.Active;
        PriorityScreenScenario.Find(dialog, "GroupName").GetComponent<TMP_InputField>().SetText("Engineers");
        PriorityScreenScenario.Click(dialog, "SaveName");

        Assert.Equal(group.Id, scenario.Data.State.GroupFor(1));
        Assert.Contains("Engineers", scenario.GroupButton(member.Row).GetComponent<ToolTip>().Text);
        Assert.Contains("Engineers", scenario.Header(group.Id).GetComponent<ToolTip>().Text);
    }

    [Fact]
    public void DoubleClickingGroupNameRenamesWithoutCollapsingItsMembers()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        GameObject header = scenario.Header("Builders");
        KButton name = PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>();
        Assert.DoesNotContain(header.Descendants<Transform>(), child => child.gameObject.name == "RenameGroup");

        name.Click();
        name.DoubleClick();

        Assert.NotNull(PDialog.Active);
        Assert.False(scenario.Builders.Collapsed);
        Assert.True(member.Row.gameObject.activeSelf);
        Assert.Equal("Builders", PriorityScreenScenario.Find(PDialog.Active, "GroupName")
            .GetComponent<TMP_InputField>().text);
        PriorityScreenScenario.Find(PDialog.Active, "GroupName")
            .GetComponent<TMP_InputField>().SetText("Engineers");
        PriorityScreenScenario.Click(PDialog.Active, "SaveName");
        Assert.Contains("Engineers", name.GetComponentInChildren<TMP_Text>().text);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(5, member.Consumer.Priorities["Build"]);
    }

    [Fact]
    public void CollapsedDefaultGroupCanBeRenamedWithoutExpandingOrOfferingDeletion()
    {
        scenario.Data.State.Get(PriorityGroupState.DefaultId).Collapsed = true;
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header(PriorityGroupState.DefaultId);
        Assert.DoesNotContain(header.Descendants<Transform>(), child => child.gameObject.name == "DeleteGroup");
        KButton name = PriorityScreenScenario.Find(header, "GroupName").GetComponent<KButton>();

        name.Click();
        name.DoubleClick();

        Assert.NotNull(PDialog.Active);
        Assert.True(scenario.Data.State.Get(PriorityGroupState.DefaultId).Collapsed);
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
                "PriorityGroupGap_" + PriorityGroupState.DefaultId, "PriorityGroup_" + PriorityGroupState.DefaultId,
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

    [Fact]
    public void DeleteIconBlendsIntoHeaderAndKeepsConfirmation()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        GameObject delete = PriorityScreenScenario.Find(header, "DeleteGroup");
        KButton collapse = PriorityScreenScenario.Find(header, "CollapseGroup").GetComponent<KButton>();
        Assert.Equal(0f, delete.GetComponent<Image>().color.a);
        Assert.Equal(collapse.fgImage.color, delete.GetComponent<KButton>().fgImage.color);

        delete.GetComponent<KButton>().Click();

        Assert.NotNull(PDialog.Active);
        Assert.NotNull(PriorityScreenScenario.Find(PDialog.Active, "ConfirmDelete"));
        Assert.Contains(scenario.Builders, scenario.Data.State.Groups);
    }

    [Fact]
    public void AssignmentDialogAppliesPresetAndSameGroupDoesNotRefreshOrResetOverrides()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        scenario.GroupButton(member.Row).GetComponent<KButton>().Click();
        PriorityScreenScenario.Click(PDialog.Active, "Assign_Builders");
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(5, member.Consumer.Priorities["Build"]);
        Assert.Equal(1, member.Consumer.Priorities["Clean"]);
        Assert.False(PDialog.Active.activeSelf);
        member.Consumer.SetPersonalPriority(scenario.Build, 2);
        scenario.PriorityLoads = 0;
        scenario.NameLoads = 0;

        scenario.Owner.AssignMember(member.Proxy, "Builders");

        Assert.Equal(2, member.Consumer.Priorities["Build"]);
        Assert.Equal(0, scenario.PriorityLoads);
        Assert.Equal(0, scenario.NameLoads);
    }

    [Fact]
    public void GroupPriorityEditReloadsOnlyThatGroupsRows()
    {
        var member = scenario.AddMember(1);
        scenario.AddMember(2);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        scenario.PriorityLoads = 0;

        PriorityScreenScenario.Find(scenario.Header("Builders"), "Build")
            .GetComponent<OptionSelector>().OnChangePriority(null, -1);

        Assert.Equal(2, scenario.PriorityLoads);
    }

    [Fact]
    public void TimedRefreshOnlyRedrawsGroupCellsThatChanged()
    {
        scenario.Owner.Arrange(null, false);
        OptionSelector build = PriorityScreenScenario.Find(scenario.Header(PriorityGroupState.DefaultId), "Build")
            .GetComponent<OptionSelector>();
        OptionSelector clean = PriorityScreenScenario.Find(scenario.Header(PriorityGroupState.DefaultId), "Clean")
            .GetComponent<OptionSelector>();
        OptionSelector.DisplayOptionInfo cleanShown = clean.Display;
        OptionSelector.DisplayOptionInfo buildShown = build.Display;

        scenario.Owner.RefreshLocations();
        Assert.Same(buildShown, build.Display);
        Immigration.Instance.SetPersonalPriority(scenario.Build, 5);
        scenario.Owner.RefreshLocations();

        Assert.NotSame(buildShown, build.Display);
        Assert.Same(JobsTableScreen.priorityInfo[5].sprite, build.Display.fgOptions[build.Display.fgIndex]);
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
        Assert.False(scenario.DefaultRow.gameObject.activeSelf);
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
        PriorityScreenScenario.Click(PDialog.Active, "ConfirmDelete");
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.Equal(2, burt.Consumer.Priorities["Build"]);
        Assert.Null(scenario.Screen.scroll_content_transform.Find("PriorityGroup_Builders"));
        Assert.Equal(3, scenario.Screen.all_sortable_rows.Count);
    }

    [Fact]
    public void HiddenScreenSkipsLocationRefreshAndVisibleScreenShowsRenamedGroup()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        GameObject button = scenario.GroupButton(member.Row);
        scenario.Data.State.Rename("Builders", "Engineers");
        scenario.Screen.Visible = false;
        Time.unscaledTime = 10;

        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");

        Assert.Contains("Builders", button.GetComponent<ToolTip>().Text);
        scenario.Screen.Visible = true;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Contains("Engineers", button.GetComponent<ToolTip>().Text);
        scenario.Data.State.Rename("Builders", "Operators");
        Time.unscaledTime = 10.99f;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Contains("Engineers", button.GetComponent<ToolTip>().Text);
        Time.unscaledTime = 11;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        ToolTip tooltip = button.GetComponent<ToolTip>();
        Assert.Contains("Operators", tooltip.Text);
        string unchanged = tooltip.Text;
        Time.unscaledTime = 12;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Same(unchanged, tooltip.Text);
    }

    [Fact]
    public void PlanetAndRocketIndicatorsFollowTravelWithoutSeparatingRoleGroups()
    {
        var ada = scenario.AddMember(1, "Ada");
        var burt = scenario.AddMember(2, "Burt");
        scenario.Owner.AssignMember(ada.Proxy, "Builders");
        scenario.Owner.AssignMember(burt.Proxy, "Builders");
        var planet = new GameObject("Planet");
        WorldContainer terra = planet.AddComponent<WorldContainer>();
        ClusterGridEntity terraEntity = planet.AddComponent<ClusterGridEntity>();
        terraEntity.Name = "Terra";
        terraEntity.Icon = new Sprite();
        var rocket = new GameObject("Rocket");
        WorldContainer capsule = rocket.AddComponent<WorldContainer>();
        ClusterGridEntity rocketEntity = rocket.AddComponent<ClusterGridEntity>();
        rocketEntity.Name = "Rocket One";
        rocketEntity.Icon = new Sprite();
        WorldExtensions.Worlds[ada.Minion.gameObject] = terra;
        WorldExtensions.Worlds[burt.Minion.gameObject] = capsule;
        scenario.Screen.worldDividers.Add(1, new GameObject("PlanetDivider"));
        scenario.Screen.worldDividers.Add(2, new GameObject("RocketDivider"));
        scenario.Owner.Arrange(null, false);
        scenario.Owner.RefreshLocations();
        GameObject adaButton = scenario.GroupButton(ada.Row);
        GameObject burtButton = scenario.GroupButton(burt.Row);
        Assert.Contains("Terra", adaButton.GetComponent<ToolTip>().Text);
        Assert.Contains("Rocket One", burtButton.GetComponent<ToolTip>().Text);
        Assert.Null(adaButton.GetComponentInChildren<TMP_Text>());
        Assert.Same(terraEntity.Icon, Badge(adaButton).sprite);
        Assert.Same(rocketEntity.Icon, Badge(burtButton).sprite);
        Assert.All(scenario.Screen.worldDividers.Values, divider => Assert.False(divider.activeSelf));
        int position = ada.Row.transform.GetSiblingIndex();
        Assert.Equal(position + 1, burt.Row.transform.GetSiblingIndex());

        WorldExtensions.Worlds.Remove(ada.Minion.gameObject);
        scenario.Owner.RefreshLocations();
        Assert.Contains("In transit", adaButton.GetComponent<ToolTip>().Text);
        Assert.Null(Badge(adaButton).sprite);
        Assert.Equal(0, Badge(adaButton).color.a);
        WorldExtensions.Worlds[ada.Minion.gameObject] = capsule;
        scenario.Owner.RefreshLocations();

        Assert.Contains("Rocket One", adaButton.GetComponent<ToolTip>().Text);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(position, ada.Row.transform.GetSiblingIndex());
        Assert.Same(rocketEntity.Icon, Badge(adaButton).sprite);
    }

    [Fact]
    public void DefaultPresetUpdatesCurrentMembersAndNewDuplicantDefaults()
    {
        var member = scenario.AddMember(1);
        member.Consumer.SetPersonalPriority(scenario.Clean, 5);
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Find(scenario.Header(PriorityGroupState.DefaultId), "Build")
            .GetComponent<OptionSelector>().OnChangePriority(null, 1);

        Assert.Equal(4, Immigration.Instance.GetPersonalPriority(scenario.Build));
        Assert.Equal(4, member.Consumer.Priorities["Build"]);
        Assert.Equal(5, member.Consumer.Priorities["Clean"]);
        Assert.Empty(scenario.Data.State.Get(PriorityGroupState.DefaultId).Priorities);
        Assert.Equal("4", scenario.Columns["Build"].widgets_by_row[scenario.DefaultRow].GetComponent<TMP_Text>().text);
    }

    [Fact]
    public void GroupRowUsesNormalColumnOrderAndWidthsWithoutPriorityDialog()
    {
        scenario.Owner.Arrange(null, false);
        GameObject header = scenario.Header("Builders");
        Assert.Equal(new[] { "GroupHeading", "Build", "Clean", "prioritize_row", "SelectMinion" },
            header.transform.Children.Select(child => child.gameObject.name));
        // The heading also covers the portrait column, so group rows do not start with an empty gap.
        Assert.Equal(PriorityScreenScenario.PortraitWidth + 2 + 128 + 2 + GroupColumn.CellWidth,
            PriorityScreenScenario.Find(header, "GroupHeading").GetComponent<LayoutElement>().minWidth);
        Assert.Equal(new[] { "CollapseGroup", "GroupName", "DeleteGroup" },
            header.transform.Find("GroupHeading").Children.Select(child => child.gameObject.name));
        float memberWidth = PriorityScreenScenario.PortraitWidth + scenario.Columns["Names"]
            .widgets_by_row[scenario.DefaultRow].GetComponent<LayoutElement>().preferredWidth +
            GroupColumn.CellWidth + 2 * scenario.DefaultRow.GetComponent<HorizontalLayoutGroup>().spacing;
        Assert.Equal(memberWidth, header.transform.Find("GroupHeading").GetComponent<LayoutElement>().preferredWidth);
        Assert.Equal(scenario.DefaultRow.GetComponent<HorizontalLayoutGroup>().spacing,
            header.GetComponent<HorizontalLayoutGroup>().spacing);
        Assert.False(scenario.DefaultRow.gameObject.activeSelf);
        // Widths come from the cached measurement after the New Duplicants row is hidden.
        PriorityGroup cooks = scenario.Data.State.Create("Cooks", new Dictionary<string, int>());
        scenario.Owner.Arrange(null, false);
        GameObject later = scenario.Header(cooks.Id);
        Assert.Equal(memberWidth, PriorityScreenScenario.Find(later, "GroupHeading").GetComponent<LayoutElement>().minWidth);
        Assert.Equal(PriorityGroupsScreen.GroupRowColor, header.GetComponent<UnityEngine.UI.Graphic>().color);
        Assert.NotNull(scenario.Scroll.viewport.GetComponent<RectMask2D>());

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
        Assert.Null(PDialog.Active);
    }

    [Fact]
    public void CompactMoveButtonKeepsGroupNameOnlyInTooltip()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        string name = new string('B', 40);
        scenario.Data.State.Rename("Builders", name);
        var planet = new GameObject("Planet");
        WorldContainer world = planet.AddComponent<WorldContainer>();
        world.Name = new string('P', 100);
        WorldExtensions.Worlds[member.Minion.gameObject] = world;

        scenario.Owner.RefreshLocations();

        GameObject button = scenario.GroupButton(member.Row);
        Assert.Null(button.GetComponentInChildren<TMP_Text>());
        Assert.Contains(world.Name, button.GetComponent<ToolTip>().Text);
        Assert.Contains(name, button.GetComponent<ToolTip>().Text);
        GameObject cell = scenario.GroupCell(member.Row);
        Assert.Equal(GroupColumn.CellWidth, cell.GetComponent<LayoutElement>().preferredWidth);
        Assert.Equal(28, cell.GetComponent<LayoutElement>().preferredHeight);
        Assert.NotNull(cell.GetComponent<RectMask2D>());
        Assert.Same(PUITuning.Images.Arrow, button.GetComponent<KButton>().fgImage.sprite);
        Assert.Equal(new[] { "Portrait", "Names", "DuplicantPriorityGroups", "Build", "Clean", "prioritize_row" },
            scenario.Columns.Keys);
        Assert.Null(scenario.Columns["DuplicantPriorityGroups"]
            .GetHeaderWidget(new GameObject("Header")).GetComponentInChildren<TMP_Text>());
    }

    [Fact]
    public void LocationIconSitsBesideMoveButtonWithItsOwnTooltip()
    {
        var member = scenario.AddMember(1);
        var planet = new GameObject("Planet");
        planet.AddComponent<WorldContainer>();
        ClusterGridEntity entity = planet.AddComponent<ClusterGridEntity>();
        entity.Name = "Terra";
        entity.Icon = new Sprite();
        WorldExtensions.Worlds[member.Minion.gameObject] = planet.GetComponent<WorldContainer>();
        scenario.Owner.RefreshLocations();
        GameObject cell = scenario.GroupCell(member.Row);
        GameObject button = scenario.GroupButton(member.Row);
        GameObject icon = PriorityScreenScenario.Find(cell, "LocationIcon");
        RectTransform buttonRect = button.transform;
        RectTransform iconRect = icon.transform;

        Assert.Same(cell.transform, buttonRect.parent);
        Assert.Same(cell.transform, iconRect.parent);
        Assert.Equal(new Vector2(0, 0.5f), buttonRect.anchorMin);
        Assert.Equal(new Vector2(1, 0.5f), iconRect.anchorMin);
        Assert.Equal(GroupColumn.ButtonSize, buttonRect.sizeDelta.x);
        Assert.Equal(GroupColumn.IconSize, iconRect.sizeDelta.x);
        Assert.True(GroupColumn.IconSize > 12);
        Assert.True(GroupColumn.ButtonSize + GroupColumn.IconSize <= GroupColumn.CellWidth);
        Assert.Same(entity.Icon, icon.GetComponent<Image>().sprite);
        Assert.True(icon.GetComponent<Image>().raycastTarget);
        Assert.Equal("Terra", icon.GetComponent<ToolTip>().Text);
    }

    private static Image Badge(GameObject button) =>
        PriorityScreenScenario.Find(button.transform.parent.gameObject, "LocationIcon").GetComponent<Image>();

    [Fact]
    public void RenamedRocketUpdatesTooltipWithoutMoving()
    {
        var member = scenario.AddMember(1);
        var rocket = new GameObject("Rocket");
        WorldContainer world = rocket.AddComponent<WorldContainer>();
        ClusterGridEntity entity = rocket.AddComponent<ClusterGridEntity>();
        entity.Name = "Rocket One";
        WorldExtensions.Worlds[member.Minion.gameObject] = world;
        scenario.Owner.RefreshLocations();

        entity.Name = "Explorer";
        scenario.Owner.RefreshLocations();

        Assert.Contains("Explorer", scenario.GroupButton(member.Row).GetComponent<ToolTip>().Text);
    }

    [Fact]
    public void LocationRefreshCachesDataPerSaveAndInvalidatesItWhenSaveChanges()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.AssignMember(member.Proxy, "Builders");
        SaveGame firstSave = SaveGame.Instance;
        int firstSaveLookups = firstSave.ComponentLookups;

        scenario.Owner.RefreshLocations();
        scenario.Owner.RefreshLocations();

        Assert.Equal(firstSaveLookups, firstSave.ComponentLookups);
        var secondSave = new SaveGame();
        var secondData = new PriorityGroupsData();
        secondSave.Attached[typeof(PriorityGroupsData)] = secondData;
        SaveGame.Instance = secondSave;

        scenario.Owner.RefreshLocations();

        Assert.Equal(1, secondSave.ComponentLookups);
        Assert.Contains("Default", scenario.GroupButton(member.Row).GetComponent<ToolTip>().Text);
        Assert.DoesNotContain("Builders", scenario.GroupButton(member.Row).GetComponent<ToolTip>().Text);
    }

    [Fact]
    public void GroupNameTextFillsItsCellRatherThanBeingCenteredAtPreferredWidth()
    {
        scenario.Owner.Arrange(null, false);
        GameObject button = PriorityScreenScenario.Find(scenario.Header("Builders"), "GroupName");
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        RelativeLayoutGroup layout = button.GetComponent<RelativeLayoutGroup>();
        Assert.Same(button.transform, label.transform.parent);
        Assert.Equal(0, layout.LeftEdges[label.gameObject]);
        Assert.Equal(1, layout.RightEdges[label.gameObject]);
    }

    [Fact]
    public void DefaultRowReflectsVanillaChangesAndCanEditCollapsedMembers()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Header(PriorityGroupState.DefaultId), "CollapseGroup");
        Immigration.Instance.SetPersonalPriority(scenario.Build, 0);

        scenario.Owner.RefreshLocations();

        OptionSelector cell = PriorityScreenScenario.Find(scenario.Header(PriorityGroupState.DefaultId), "Build")
            .GetComponent<OptionSelector>();
        Assert.Equal(0, cell.Display.fgIndex);
        cell.OnChangePriority(null, -1);
        Assert.Equal(5, Immigration.Instance.GetPersonalPriority(scenario.Build));
        Assert.Equal(5, member.Consumer.Priorities["Build"]);
        Assert.False(member.Row.gameObject.activeSelf);
        Assert.Equal(5, cell.Display.fgIndex);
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
        Assert.Contains("(0)", PriorityScreenScenario.Find(scenario.Header("Builders"), "GroupName")
            .GetComponentInChildren<TMP_Text>().text);
        Assert.EndsWith("\nNew Duplicants", PriorityScreenScenario.Find(
            scenario.Header(PriorityGroupState.DefaultId), "GroupName").GetComponentInChildren<TMP_Text>().text);
        Assert.DoesNotContain("New Duplicants", PriorityScreenScenario.Find(scenario.Header("Builders"),
            "GroupName").GetComponentInChildren<TMP_Text>().text);
        var member = scenario.AddMember(1);

        scenario.Owner.Arrange(null, false);

        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.True(member.Row.transform.GetSiblingIndex() >
            scenario.Header(PriorityGroupState.DefaultId).transform.GetSiblingIndex());
        Assert.True(member.Row.transform.GetSiblingIndex() < scenario.Header("Builders").transform.GetSiblingIndex());
        Assert.Empty(member.Consumer.Priorities);
    }

    [Fact]
    public void ReplacingDialogThenHidingScreenClosesTheCurrentDialog()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.ShowAssignment(member.Minion);
        GameObject previous = PDialog.Active;
        scenario.Owner.ShowAssignment(member.Minion);
        GameObject current = PDialog.Active;
        Assert.False(previous.activeSelf);
        Assert.True(current.activeSelf);

        PriorityGroupDragVisibility.Prefix(scenario.Screen, false);

        Assert.False(current.activeSelf);
    }

    [Fact]
    public void AssignmentDialogListsDefaultFirstLikeTheScreen()
    {
        PriorityGroup defaultGroup = scenario.Data.State.Get(PriorityGroupState.DefaultId);
        scenario.Data.State.Groups.Remove(defaultGroup);
        scenario.Data.State.Groups.Add(defaultGroup);
        var member = scenario.AddMember(1);

        scenario.Owner.ShowAssignment(member.Minion);

        Assert.Equal(new[] { "Assign_" + PriorityGroupState.DefaultId, "Assign_Builders" },
            PDialog.Active.Descendants<Transform>().Select(node => node.gameObject.name)
                .Where(name => name.StartsWith("Assign_")));
    }

    [Fact]
    public void HidingScreenClosesItsOpenAssignmentDialog()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.ShowAssignment(member.Minion);
        GameObject dialog = PDialog.Active;

        PriorityGroupDragVisibility.Prefix(scenario.Screen, false);

        Assert.False(dialog.activeSelf);
    }
}
