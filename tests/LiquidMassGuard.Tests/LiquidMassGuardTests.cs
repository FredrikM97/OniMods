using LiquidMassGuard;

public sealed class LiquidMassGuardTests
{
    public LiquidMassGuardTests()
    {
        LiquidGuardOptions.DryRun = false;
        SimMessages.ConsumedCells.Clear();
        NotificationManager.Instance = new NotificationManager();
        Debug.Warnings.Clear();
        Debug.Errors.Clear();
        Grid.Mass = Enumerable.Repeat(2000f, 9).ToArray();
        Grid.Mass[5] = 1000000f;
        Grid.Element = Enumerable.Range(0, 9)
            .Select(_ => new Element { IsLiquid = true, id = SimHashes.Water }).ToArray();
        Grid.ElementIdx = new ushort[9];
        Grid.WorldIdx = new byte[9];
    }

    [Fact]
    public void DryRunReportsDetectionWithoutRequestingAnyMassRemoval()
    {
        LiquidGuardOptions.DryRun = true;

        new LiquidGuard().RequestRemoval(5, SimHashes.Water, Grid.Mass[5], 0);

        Assert.Empty(SimMessages.ConsumedCells);
        Assert.Contains("no liquid was removed",
            Assert.Single(NotificationManager.Instance.Notifications).ResolveTooltip());
    }

    [Fact]
    public void NormalModeStillRequestsRemovalFromDetectedAndAdjacentCells()
    {
        new LiquidGuard().RequestRemoval(5, SimHashes.Water, Grid.Mass[5], 0);

        Assert.Equal(new[] { 5, 4, 6, 7, 3 }, SimMessages.ConsumedCells);
        Assert.Contains("Requested removal",
            Assert.Single(NotificationManager.Instance.Notifications).ResolveTooltip());
    }
}
