using System.Reflection;
using DuplicantPriorityGroups;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Xunit;

public sealed class PriorityGroupDragTests : IDisposable
{
    private readonly PriorityScreenScenario scenario = new();
    public void Dispose() => scenario.Dispose();
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellingDragRestoresOriginalAppearanceAndInput(bool disable)
    {
        var (source, owner, pointer, _) = Source();
        CanvasGroup appearance = source.GetComponentInParent<TableRow>().gameObject.AddComponent<CanvasGroup>();
        appearance.alpha = 0.8f;
        appearance.blocksRaycasts = false;
        source.OnBeginDrag(pointer);
        Assert.False(pointer.eligibleForClick);
        Assert.True(appearance.alpha < 0.8f);

        if (disable)
            Lifecycle(source, "OnDisable");
        else
            source.OnEndDrag(pointer);

        Assert.Equal(0.8f, appearance.alpha);
        Assert.False(appearance.blocksRaycasts);
        Assert.False(source.TryAssign(owner, "Builders"));
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        source.OnEndDrag(pointer);
        Assert.Equal(0.8f, appearance.alpha);
    }

    [Fact]
    public void DisablingAndReopeningButtonDoesNotLeaveRaycastsBlocked()
    {
        var (source, owner, pointer, _) = Source();
        source.OnBeginDrag(pointer);
        CanvasGroup appearance = source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>();
        Assert.False(appearance.blocksRaycasts);

        Lifecycle(source, "OnDisable");

        Assert.True(appearance.blocksRaycasts);
        source.OnBeginDrag(pointer);
        Assert.True(source.TryAssign(owner, "Builders"));
        Assert.True(appearance.blocksRaycasts);
    }

    [Fact]
    public void LosingFocusCancelsDragAndDoesNotAssign()
    {
        var (source, owner, pointer, _) = Source();
        source.OnBeginDrag(pointer);

        Lifecycle(source, "OnApplicationFocus", false);

        Assert.True(source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>().blocksRaycasts);
        Assert.False(source.TryAssign(owner, "Builders"));
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
    }

    [Fact]
    public void HidingOptimizedScreenCancelsDragWithoutDisablingTheButton()
    {
        var (source, _, pointer, _) = Source();
        var screenObject = new GameObject("Priorities");
        JobsTableScreen screen = screenObject.AddComponent<JobsTableScreen>();
        PriorityGroupsScreen owner = screenObject.AddComponent<PriorityGroupsScreen>();
        source.Initialize(owner);
        source.GetComponentInParent<TableRow>().transform.SetParent(screen.transform, false);
        source.OnBeginDrag(pointer);
        PriorityGroupDropTarget target = Target(owner);
        target.OnPointerEnter(pointer);
        Assert.True(Highlight(target).activeSelf);

        PriorityGroupDragVisibility.Prefix(screen, true);
        Assert.True(source.CanAssign(owner));
        PriorityGroupDragVisibility.Prefix(screen, false);

        Assert.True(source.gameObject.activeSelf);
        Assert.True(source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>().blocksRaycasts);
        Assert.False(source.TryAssign(owner, "Builders"));
        Assert.False(Highlight(target).activeSelf);
    }

    [Fact]
    public void DroppingCallsAssignmentOnceAndRestoresBeforeRebuilding()
    {
        var (source, owner, pointer, proxy) = Source();
        PriorityGroupDropTarget target = Target(owner);
        source.OnBeginDrag(pointer);
        ((MinionIdentity)proxy.target).GetComponent<ChoreConsumer>().BeforeSet = () =>
        {
            Assert.True(source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.False(source.CanAssign(owner));
            Lifecycle(source, "OnDisable");
        };
        scenario.PriorityLoads = 0;
        target.OnDrop(pointer);
        source.OnEndDrag(pointer);
        target.OnDrop(pointer);

        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(2, scenario.PriorityLoads);
    }

    [Fact]
    public void AssignmentErrorDoesNotLeaveSourceOrHighlightStuck()
    {
        var (source, owner, pointer, proxy) = Source();
        PriorityGroupDropTarget target = Target(owner);
        source.OnBeginDrag(pointer);
        target.OnPointerEnter(pointer);
        ((MinionIdentity)proxy.target).GetComponent<ChoreConsumer>().BeforeSet =
            () => throw new InvalidOperationException("Assignment failed");

        Assert.Throws<InvalidOperationException>(() => target.OnDrop(pointer));

        Assert.True(source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>().blocksRaycasts);
        Assert.False(Highlight(target).activeSelf);
        Assert.False(source.CanAssign(owner));
    }

    [Fact]
    public void OnlyActiveLeftDragCanHighlightAndAssignWithinItsOwnScreen()
    {
        var (source, owner, pointer, _) = Source();
        var other = new PriorityGroupsScreen();
        PriorityGroupDropTarget target = Target(other);
        pointer.button = PointerEventData.InputButton.Right;
        source.OnBeginDrag(pointer);
        Assert.True(pointer.eligibleForClick);
        Assert.False(source.TryAssign(owner, "Builders"));

        pointer.button = PointerEventData.InputButton.Left;
        source.OnBeginDrag(pointer);
        target.OnPointerEnter(pointer);
        target.OnDrop(pointer);
        Assert.Null(Highlight(target));
        Assert.Equal(PriorityGroupState.DefaultId, scenario.Data.State.GroupFor(1));
        Assert.True(source.CanAssign(owner));
        Assert.True(source.TryAssign(owner, "Builders"));
    }

    [Fact]
    public void HighlightClearsOnPointerExitCancellationAndTargetDisable()
    {
        var (source, owner, pointer, _) = Source();
        PriorityGroupDropTarget target = Target(owner);
        target.OnPointerEnter(pointer);
        Assert.Null(Highlight(target));
        source.OnBeginDrag(pointer);
        target.OnPointerEnter(pointer);
        Assert.True(Highlight(target).activeSelf);
        target.OnPointerExit(pointer);
        Assert.False(Highlight(target).activeSelf);
        target.OnPointerEnter(pointer);
        Lifecycle(source, "OnDisable");
        Assert.False(Highlight(target).activeSelf);
        source.OnBeginDrag(pointer);
        target.OnPointerEnter(pointer);
        Lifecycle(target, "OnDisable");
        Assert.False(Highlight(target).activeSelf);
    }

    [Fact]
    public void DropUsesStableProxyAfterDuplicantIsReplacedDuringDrag()
    {
        var (source, owner, pointer, proxy) = Source();
        source.OnBeginDrag(pointer);
        var original = (MinionIdentity)proxy.target;
        var restored = new MinionIdentity { Owner = original.Owner };
        restored.Attached[typeof(ChoreConsumer)] = new ChoreConsumer();
        proxy.target = restored;

        Assert.True(source.TryAssign(owner, "Builders"));
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.Equal(5, restored.GetComponent<ChoreConsumer>().Priorities["Build"]);
        source.OnBeginDrag(pointer);
        proxy.target = null;
        Assert.False(source.TryAssign(owner, "Builders"));
        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        source.OnEndDrag(pointer);
        Assert.True(source.GetComponentInParent<TableRow>().GetComponent<CanvasGroup>().blocksRaycasts);
    }

    [Theory]
    [InlineData(50, 95, 1)]
    [InlineData(50, 5, -1)]
    [InlineData(50, 50, 0)]
    [InlineData(-1, 95, 0)]
    [InlineData(101, 5, 0)]
    [InlineData(50, 101, 0)]
    [InlineData(50, -1, 0)]
    public void EdgeScrollingOnlyRunsInsideViewportEdges(float x, float y, float direction)
    {
        Assert.Equal(direction, PriorityGroupDragSource.ScrollDirection(new Rect(0, 0, 100, 100),
            new Vector2(x, y)));
    }

    [Fact]
    public void EdgeScrollIsClampedAndStopsWhenDragEndsOrContentFits()
    {
        var (source, _, pointer, _) = Source();
        ScrollRect scroll = source.GetComponentInParent<ScrollRect>();
        scroll.content.rect = new Rect(0, 0, 100, 200);
        pointer.position = new Vector2(50, 95);
        source.OnBeginDrag(pointer);
        Assert.Same(source, scenario.Owner.ActiveDrag);
        source.Scroll();
        Assert.Equal(0.7f, scroll.verticalNormalizedPosition);
        scroll.verticalNormalizedPosition = 0.99f;
        source.Scroll();
        Assert.Equal(1, scroll.verticalNormalizedPosition);
        pointer.position = new Vector2(50, 5);
        source.OnDrag(pointer);
        source.Scroll();
        Assert.Equal(0.8f, scroll.verticalNormalizedPosition);
        scroll.content.rect = scroll.viewport.rect;
        source.Scroll();
        Assert.Equal(0.8f, scroll.verticalNormalizedPosition);
        source.OnEndDrag(pointer);
        Assert.Null(scenario.Owner.ActiveDrag);
        scroll.content.rect = new Rect(0, 0, 100, 200);
        source.Scroll();
        Assert.Equal(0.8f, scroll.verticalNormalizedPosition);
    }

    [Fact]
    public void ScreenUpdateScrollsOnlyTheActiveDrag()
    {
        var (source, owner, pointer, _) = Source();
        ScrollRect scroll = source.GetComponentInParent<ScrollRect>();
        scroll.content.rect = new Rect(0, 0, 100, 200);
        pointer.position = new Vector2(50, 95);
        float before = scroll.verticalNormalizedPosition;
        Lifecycle(owner, "Update");
        Assert.Equal(before, scroll.verticalNormalizedPosition);

        source.OnBeginDrag(pointer);
        Lifecycle(owner, "Update");

        Assert.True(scroll.verticalNormalizedPosition > before);
    }

    [Fact]
    public void DroppingOnAnotherGroupsDuplicantRowJoinsThatGroupAndLightsItsHeader()
    {
        var (source, owner, pointer, _) = Source();
        var builder = scenario.AddMember(2, "Bob");
        owner.AssignMember(builder.Proxy, "Builders");
        PriorityGroupDropTarget row = builder.Row.GetComponent<PriorityGroupDropTarget>();
        PriorityGroupDropTarget header = scenario.Header("Builders").GetComponent<PriorityGroupDropTarget>();
        source.OnBeginDrag(pointer);

        row.OnPointerEnter(pointer);
        Assert.True(Highlight(header).activeSelf);
        Assert.Null(Highlight(row));
        row.OnDrop(pointer);

        Assert.Equal("Builders", scenario.Data.State.GroupFor(1));
        Assert.False(Highlight(header).activeSelf);
    }

    [Fact]
    public void DragLiftsACopyOfTheRowThatKeepsItsGrabPointAndIsRemovedAfterwards()
    {
        var (source, _, pointer, proxy) = Source();
        TableRow row = source.GetComponentInParent<TableRow>();
        pointer.position = new Vector2(300, 400);
        source.OnBeginDrag(pointer);
        GameObject preview = PriorityScreenScenario.Find(scenario.CanvasRect.gameObject, "PriorityGroupDragPreview");
        Assert.False(preview.GetComponent<CanvasGroup>().blocksRaycasts);
        GameObject copy = PriorityScreenScenario.Find(preview, row.gameObject.name);
        Assert.NotSame(row.gameObject, copy);
        Assert.All(copy.Descendants<Graphic>(), graphic => Assert.False(graphic.raycastTarget));
        Assert.False(copy.GetComponent<TableRow>().enabled);
        CrewPortrait portrait = preview.Descendants<CrewPortrait>()
            .Single(found => found.gameObject.activeInHierarchy);
        Assert.Same(proxy.target, portrait.Identity);
        Assert.True(row.GetComponent<CanvasGroup>().alpha < 1);
        Vector3 start = preview.transform.localPosition;

        pointer.position = new Vector2(500, 200);
        source.OnDrag(pointer);
        Vector3 moved = preview.transform.localPosition;
        Assert.Equal(200, moved.x - start.x, 3);
        Assert.Equal(-200, moved.y - start.y, 3);

        source.OnEndDrag(pointer);
        Assert.DoesNotContain(scenario.CanvasRect.gameObject.Descendants<Transform>(),
            node => node.gameObject.name == "PriorityGroupDragPreview" && node.gameObject.activeSelf);
        Assert.Equal(1, row.GetComponent<CanvasGroup>().alpha);
    }

    [Fact]
    public void StartingADragClearsTheClickedDuplicant()
    {
        var (source, owner, pointer, _) = Source();
        owner.Arrange(null, false);
        owner.TogglePick(source.GetComponentInParent<TableRow>());
        Assert.True(PriorityScreenScenario.MoveShown(scenario.Header("Builders")));

        source.OnBeginDrag(pointer);

        Assert.Null(owner.Picked);
        Assert.False(PriorityScreenScenario.MoveShown(scenario.Header("Builders")));
    }

    private (PriorityGroupDragSource, PriorityGroupsScreen, PointerEventData, MinionAssignablesProxy) Source()
    {
        var member = scenario.AddMember(1);
        GameObject button = scenario.MemberDragArea(member.Row);
        PriorityGroupDragSource source = button.GetComponent<PriorityGroupDragSource>();
        return (source, scenario.Owner, new PointerEventData { pointerDrag = button }, member.Proxy);
    }

    private static PriorityGroupDropTarget Target(PriorityGroupsScreen owner)
    {
        var go = new GameObject("Group");
        PriorityGroupDropTarget target = go.AddComponent<PriorityGroupDropTarget>();
        target.Initialize(owner, "Builders");
        return target;
    }

    private static GameObject Highlight(PriorityGroupDropTarget target) =>
        (GameObject)typeof(PriorityGroupDropTarget).GetField("highlight",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    private static void Lifecycle(object component, string method, params object[] arguments) =>
        component.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(component, arguments);
}
