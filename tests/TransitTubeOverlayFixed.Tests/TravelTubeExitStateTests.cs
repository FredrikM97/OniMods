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
}
