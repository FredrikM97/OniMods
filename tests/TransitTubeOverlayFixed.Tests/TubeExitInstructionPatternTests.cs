using System.Reflection.Emit;
using TransitTubeOverlay;
using Xunit;

public sealed class TubeExitInstructionPatternTests
{
    [Fact]
    public void MatchesTubeTypeChecksWithShortOrLongBranches()
    {
        Assert.True(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "endNavType", OpCodes.Ldc_I4_8, null, OpCodes.Beq_S, 8));
        Assert.True(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "endNavType", OpCodes.Ldc_I4_8, null, OpCodes.Beq, 8));
    }

    [Fact]
    public void MatchesTubeTypeChecksWithExplicitIntegerOperand()
    {
        Assert.True(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "endNavType", OpCodes.Ldc_I4, 8, OpCodes.Beq_S, 8));
    }

    [Fact]
    public void RejectsUnrelatedFieldsValuesAndBranches()
    {
        Assert.False(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "startNavType", OpCodes.Ldc_I4_8, null, OpCodes.Beq_S, 8));
        Assert.False(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "endNavType", OpCodes.Ldc_I4_7, null, OpCodes.Beq_S, 8));
        Assert.False(TubeExitInstructionPattern.MatchesTubeTypeCheck(
            "endNavType", OpCodes.Ldc_I4_8, null, OpCodes.Bne_Un_S, 8));
    }
}
