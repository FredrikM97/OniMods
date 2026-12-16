using SuitDockResupply;
using UnityEngine;
using Xunit;

public sealed class DockResupplyTests
{
    public DockResupplyTests()
    {
        KMonoBehaviour.isLoadingScene = false;
    }

    [Fact]
    public void DroppedSuitImmediatelyRequestsOnlyItsOriginalDockOnce()
    {
        var (dock, tracker) = CreateDock();
        var (otherDock, _) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);

        Unequip(suit);
        Unequip(suit);

        Assert.Equal(1, dock.Requests);
        Assert.Equal(0, otherDock.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturnToAnyDockStopsTracking(bool returnToOriginalDock)
    {
        var (dock, tracker) = CreateDock();
        var (otherDock, _) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);

        Return(suit, returnToOriginalDock ? dock : otherDock);
        Unequip(suit);

        Assert.Equal(0, dock.Requests);
        Assert.Equal(0, otherDock.Requests);
    }

    [Fact]
    public void RefilledDockDoesNotRequestAnotherSuit()
    {
        var (dock, tracker) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);
        dock.Outfit = CreateSuit().GetComponent<KPrefabID>();

        Unequip(suit);
        dock.Outfit = null;
        Unequip(suit);

        Assert.Equal(0, dock.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuickTransferToAnotherDockReplacesOriginalAssociation(bool destroyed)
    {
        var (firstDock, firstTracker) = CreateDock();
        var (secondDock, secondTracker) = CreateDock();
        Equippable suit = CreateSuit();
        firstTracker.Track(suit);
        secondTracker.Track(suit);

        if (destroyed)
            suit.GetComponent<SuitOrigin>().TestCleanUp();
        else
            Unequip(suit);

        Assert.Equal(0, firstDock.Requests);
        Assert.Equal(1, secondDock.Requests);
    }

    [Fact]
    public void NewPickupReplacesThePreviousBorrowedSuit()
    {
        var (dock, tracker) = CreateDock();
        Equippable first = CreateSuit();
        Equippable second = CreateSuit();
        tracker.Track(first);
        tracker.Track(second);

        Unequip(first);
        Assert.Equal(0, dock.Requests);

        Unequip(second);
        Assert.Equal(1, dock.Requests);
    }

    [Fact]
    public void DestroyedBorrowedSuitRequestsResupplyOnce()
    {
        var (dock, tracker) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);
        SuitOrigin origin = suit.GetComponent<SuitOrigin>();

        origin.TestCleanUp();
        origin.TestCleanUp();

        Assert.Equal(1, dock.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SceneUnloadDoesNotRequestResupply(bool destroyed)
    {
        var (dock, tracker) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);
        KMonoBehaviour.isLoadingScene = true;

        if (destroyed)
            suit.GetComponent<SuitOrigin>().TestCleanUp();
        else
            Unequip(suit);

        Assert.Equal(0, dock.Requests);
    }

    [Fact]
    public void ManualCancellationStopsAutomaticResupply()
    {
        var (dock, tracker) = CreateDock();
        Equippable suit = CreateSuit();
        tracker.Track(suit);
        DockCancellationPatch.Postfix(dock);

        Unequip(suit);

        Assert.Equal(0, dock.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlySuccessfulPickupStartsTracking(bool succeeded)
    {
        var (dock, _) = CreateDock();
        Equippable suit = CreateSuit();
        dock.Outfit = suit.GetComponent<KPrefabID>();
        SuitPickupPatch.Prefix(dock, out KPrefabID state);
        var equipment = new Equipment { Suit = succeeded ? suit : null };

        SuitPickupPatch.Postfix(dock, equipment, state);
        dock.Outfit = null;
        Unequip(suit);

        Assert.Equal(succeeded ? 1 : 0, dock.Requests);
    }

    private static void Return(Equippable suit, SuitLocker dock)
    {
        SuitReturn.Prefix();
        try
        {
            Unequip(suit);
            dock.Outfit = suit.GetComponent<KPrefabID>();
        }
        finally
        {
            SuitReturn.Finalizer();
        }
    }

    private static void Unequip(Equippable suit)
    {
        suit.isEquipped = false;
        suit.GetComponent<SuitOrigin>().TestTrigger((int)GameHashes.UnequippedItemEquippable);
    }

    private static (SuitLocker, DockResupply) CreateDock()
    {
        var go = new GameObject();
        return (go.AddOrGet<SuitLocker>(), go.AddOrGet<DockResupply>());
    }

    private static Equippable CreateSuit()
    {
        var go = new GameObject();
        go.AddOrGet<KPrefabID>();
        Equippable suit = go.AddOrGet<Equippable>();
        suit.isEquipped = true;
        go.AddOrGet<SuitOrigin>();
        return suit;
    }
}
