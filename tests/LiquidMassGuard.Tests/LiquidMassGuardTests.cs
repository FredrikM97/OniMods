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
        ElementLoader.elements = new List<Element> { Grid.Element[0] };
        GameClock.Instance = new GameClock();
        SpeedControlScreen.Instance = null;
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

    [Fact]
    public void ScansEachSliceAfterFiveSecondsAndUsesElapsedTimeForChangeRate()
    {
        var guard = new LiquidGuard();
        guard.Sim1000ms(1f);
        for (int second = 1; second <= 5; second++)
        {
            GameClock.Instance.Time = second;
            guard.Sim1000ms(1f);
        }
        Grid.Mass[5] += 5000f;

        for (int second = 6; second <= 7; second++)
        {
            GameClock.Instance.Time = second;
            guard.Sim1000ms(1f);
        }

        Assert.Empty(SimMessages.ConsumedCells);
        GameClock.Instance.Time = 8;
        guard.Sim1000ms(1f);

        Assert.Contains(5, SimMessages.ConsumedCells);
    }

    [Fact]
    public void IgnoresChangesBelowTheFiveSecondAverageThreshold()
    {
        var guard = new LiquidGuard();
        guard.Sim1000ms(1f);
        for (int second = 1; second <= 5; second++)
        {
            GameClock.Instance.Time = second;
            guard.Sim1000ms(1f);
        }
        Grid.Mass[5] += 4999f;

        for (int second = 6; second <= 8; second++)
        {
            GameClock.Instance.Time = second;
            guard.Sim1000ms(1f);
        }

        Assert.Empty(SimMessages.ConsumedCells);
    }
}
