using TransitTubeOverlay;
using Xunit;

public sealed class TravelTubeExitStateTests
{
    [Fact]
    public void ExitStateIsIndependentPerTubeAndCanBeCleared()
    {
        var markedTube = new TravelTube();
        var otherTube = new TravelTube();

        Assert.False(markedTube.GetIsValidExitOnly());
        Assert.False(otherTube.GetIsValidExitOnly());

        markedTube.SetIsValidExitOnly(true);

        Assert.True(markedTube.GetIsValidExitOnly());
        Assert.False(otherTube.GetIsValidExitOnly());

        markedTube.SetIsValidExitOnly(false);
        Assert.False(markedTube.GetIsValidExitOnly());
    }

    [Fact]
    public void ClearForgetsEveryMarkedTube()
    {
        var first = new TravelTube();
        var second = new TravelTube();
        first.SetIsValidExitOnly(true);
        second.SetIsValidExitOnly(true);

        TravelTubeExt.Clear();

        Assert.False(first.GetIsValidExitOnly());
        Assert.False(second.GetIsValidExitOnly());
    }
}
