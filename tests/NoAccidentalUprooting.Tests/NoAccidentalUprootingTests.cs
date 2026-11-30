using NoAccidentalUprooting;

public sealed class NoAccidentalUprootingTests
{
    [Fact]
    public void DigCommandsDoNotUprootAPlantCoveredByAnySolidTile()
    {
        Grid.Solid[10] = true;
        var plant = new Uprootable { Cell = 10 };

        Assert.False(PreventCoveredPlantMarkForDigPatch.Prefix(plant));
        Assert.False(PreventCoveredPlantImmediateDigPatch.Prefix(plant));
    }

    [Fact]
    public void DigCommandsCanStillUprootAPlantInAnOpenCell()
    {
        var plant = new Uprootable { Cell = 11 };

        Assert.True(PreventCoveredPlantMarkForDigPatch.Prefix(plant));
        Assert.True(PreventCoveredPlantImmediateDigPatch.Prefix(plant));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    public void InvalidCellDoesNotBlockNormalDigBehavior(int cell)
    {
        var plant = new Uprootable { Cell = cell };

        Assert.True(PreventCoveredPlantMarkForDigPatch.Prefix(plant));
        Assert.True(PreventCoveredPlantImmediateDigPatch.Prefix(plant));
    }

    [Fact]
    public void MissingPlantDoesNotBlockNormalDigBehavior()
    {
        Assert.False(PlantUprootProtection.IsBlockedBySolidTile(null));
    }
}
