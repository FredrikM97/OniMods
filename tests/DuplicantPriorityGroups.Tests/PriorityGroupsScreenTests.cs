using DuplicantPriorityGroups;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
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

        PriorityScreenScenario.Click(scenario.Header(group.Id), "RenameGroup");
        dialog = PDialog.Active;
        PriorityScreenScenario.Find(dialog, "GroupName").GetComponent<TMP_InputField>().SetText("Engineers");
        PriorityScreenScenario.Click(dialog, "SaveName");

        Assert.Equal(group.Id, scenario.Data.State.GroupFor(1));
        Assert.Contains("Engineers", scenario.GroupButton(member.Row).GetComponentInChildren<TMP_Text>().text);
        Assert.Contains("Engineers", scenario.Header(group.Id).GetComponent<ToolTip>().Text);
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
        PriorityScreenScenario.Click(scenario.Header("Builders"), "EditPreset");
        GameObject dialog = PDialog.Active;

        PriorityScreenScenario.Click(PriorityScreenScenario.Find(dialog, "Build"), "Lower");

        Assert.Equal(4, first.Consumer.Priorities["Build"]);
        Assert.Equal(4, second.Consumer.Priorities["Build"]);
        Assert.Equal(4, first.Consumer.Priorities["Clean"]);
        Assert.Equal(3, second.Consumer.Priorities["Clean"]);
        Assert.Empty(unrelated.Consumer.Priorities);
        PriorityScreenScenario.Click(PriorityScreenScenario.Find(dialog, "Clean"), "Raise");
        Assert.Equal(2, first.Consumer.Priorities["Clean"]);
        Assert.Equal(2, second.Consumer.Priorities["Clean"]);
        Assert.Equal(0, scenario.NameLoads);
        Assert.True(dialog.activeSelf);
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
        Assert.True(scenario.DefaultRow.transform.GetSiblingIndex() <
            scenario.Header(PriorityGroupState.DefaultId).transform.GetSiblingIndex());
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

        Assert.Contains("Builders", button.GetComponentInChildren<TMP_Text>().text);
        scenario.Screen.Visible = true;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Contains("Engineers", button.GetComponentInChildren<TMP_Text>().text);
        scenario.Data.State.Rename("Builders", "Operators");
        Time.unscaledTime = 10.99f;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Contains("Engineers", button.GetComponentInChildren<TMP_Text>().text);
        Time.unscaledTime = 11;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        Assert.Contains("Operators", label.text);
        string unchanged = label.text;
        Time.unscaledTime = 12;
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");
        Assert.Same(unchanged, label.text);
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
        Assert.Contains("Terra", adaButton.GetComponentInChildren<TMP_Text>().text);
        Assert.Contains("Rocket One", burtButton.GetComponentInChildren<TMP_Text>().text);
        Assert.Same(terraEntity.Icon, adaButton.GetComponent<KButton>().fgImage.sprite);
        Assert.Same(rocketEntity.Icon, burtButton.GetComponent<KButton>().fgImage.sprite);
        Assert.All(scenario.Screen.worldDividers.Values, divider => Assert.False(divider.activeSelf));
        int position = ada.Row.transform.GetSiblingIndex();
        Assert.Equal(position + 1, burt.Row.transform.GetSiblingIndex());

        WorldExtensions.Worlds.Remove(ada.Minion.gameObject);
        scenario.Owner.RefreshLocations();
        Assert.Contains("In transit", adaButton.GetComponentInChildren<TMP_Text>().text);
        Assert.Null(adaButton.GetComponent<KButton>().fgImage.sprite);
        Assert.Equal(0, adaButton.GetComponent<KButton>().fgImage.color.a);
        WorldExtensions.Worlds[ada.Minion.gameObject] = capsule;
        scenario.Owner.RefreshLocations();

        Assert.Contains("Rocket One", adaButton.GetComponentInChildren<TMP_Text>().text);
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(position, ada.Row.transform.GetSiblingIndex());
        Assert.Same(rocketEntity.Icon, adaButton.GetComponent<KButton>().fgImage.sprite);
    }

    [Fact]
    public void DefaultPresetUpdatesCurrentMembersAndNewDuplicantDefaults()
    {
        var member = scenario.AddMember(1);
        member.Consumer.SetPersonalPriority(scenario.Clean, 5);
        scenario.Owner.Arrange(null, false);
        PriorityScreenScenario.Click(scenario.Header(PriorityGroupState.DefaultId), "EditPreset");
        PriorityScreenScenario.Click(PriorityScreenScenario.Find(PDialog.Active, "Build"), "Raise");

        Assert.Equal(4, Immigration.Instance.GetPersonalPriority(scenario.Build));
        Assert.Equal(4, member.Consumer.Priorities["Build"]);
        Assert.Equal(5, member.Consumer.Priorities["Clean"]);
        Assert.Empty(scenario.Data.State.Get(PriorityGroupState.DefaultId).Priorities);
        Assert.Equal("4", scenario.Columns["Build"].widgets_by_row[scenario.DefaultRow].GetComponent<TMP_Text>().text);
    }

    [Fact]
    public void EmptyGroupsRemainAvailableAndNewDuplicantsAppearUnderDefault()
    {
        scenario.Owner.Arrange(null, false);
        Assert.Contains("(0)", PriorityScreenScenario.Find(scenario.Header("Builders"), "CollapseGroup")
            .GetComponentInChildren<TMP_Text>().text);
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
    public void HidingScreenClosesItsOpenAssignmentDialog()
    {
        var member = scenario.AddMember(1);
        scenario.Owner.ShowAssignment(member.Minion);
        GameObject dialog = PDialog.Active;

        PriorityGroupDragVisibility.Prefix(scenario.Screen, false);

        Assert.False(dialog.activeSelf);
    }
}
