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

    [Fact]
    public void InvalidCellDoesNotBlockNormalDigBehavior()
    {
        var plant = new Uprootable { Cell = -1 };

        Assert.True(PreventCoveredPlantMarkForDigPatch.Prefix(plant));
        Assert.True(PreventCoveredPlantImmediateDigPatch.Prefix(plant));
    }
}
