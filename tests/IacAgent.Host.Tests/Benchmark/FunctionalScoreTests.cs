using IacAgent.Host.Benchmark;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class FunctionalScoreTests
{
    [Fact]
    public void VGate_ValidatePassed_ReturnsOne()
    {
        var gates = new RunGateDocument[] { new() { Name = "validate", Passed = true, IssueCount = 0, BlockingCount = 0 } };

        Assert.Equal(1, FunctionalScore.VGate(gates));
    }

    [Fact]
    public void VGate_ValidateFailedOrMissing_ReturnsZero()
    {
        var failed = new RunGateDocument[] { new() { Name = "validate", Passed = false, IssueCount = 1, BlockingCount = 1 } };

        Assert.Equal(0, FunctionalScore.VGate(failed));
        Assert.Equal(0, FunctionalScore.VGate(null));
    }

    [Fact]
    public void SIntent_HalfTheGroups_ReturnsHalf()
    {
        IReadOnlyList<IReadOnlyList<string>> expect = [["aws_lambda_function"], ["aws_s3_bucket"]];
        var types = new Dictionary<string, int> { ["aws_lambda_function"] = 1 };

        Assert.Equal(0.5m, FunctionalScore.SIntent(expect, types));
    }

    [Fact]
    public void SIntent_NoExpect_ReturnsNull()
    {
        Assert.Null(FunctionalScore.SIntent(null, new Dictionary<string, int>()));
        Assert.Null(FunctionalScore.SIntent([], new Dictionary<string, int>()));
    }

    [Fact]
    public void SFunc_ValidateFailed_IsZeroEvenWhenIntentIsComplete()
    {
        Assert.Equal(0m, FunctionalScore.SFunc(0, 1m));
        Assert.Equal("0", FunctionalScore.Format(FunctionalScore.SFunc(0, 1m)));
    }

    [Fact]
    public void SFunc_NoIntent_IsEmpty()
    {
        Assert.Null(FunctionalScore.SFunc(1, null));
        Assert.Equal(string.Empty, FunctionalScore.Format(null));
    }

    [Fact]
    public void SFunc_HalfTheGroupsAndValidatePassed_IsHalf()
    {
        Assert.Equal("0.5", FunctionalScore.Format(FunctionalScore.SFunc(1, 0.5m)));
    }
}
