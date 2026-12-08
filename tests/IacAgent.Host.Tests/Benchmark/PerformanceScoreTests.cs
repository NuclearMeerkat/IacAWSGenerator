using IacAgent.Host.Benchmark;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class PerformanceScoreTests
{
    [Fact]
    public void SPerf_ThirtySeconds_IsNearTheTop()
    {
        Assert.Equal(0.9m, PerformanceScore.SPerf(30_000, 0));
    }

    [Fact]
    public void SPerf_TwoMinutes_IsNoticeablyLower()
    {
        Assert.Equal(0.6m, PerformanceScore.SPerf(120_000, 0));
    }

    [Fact]
    public void SPerf_PastTheCap_IsZero()
    {
        Assert.Equal(0m, PerformanceScore.SPerf(300_000, 0));
    }

    [Fact]
    public void CliMs_SumsValidateAndCheckovOnly()
    {
        var iterations = new IacAgent.Host.Recording.RunIterationDocument[]
        {
            new()
            {
                Gates =
                [
                    new() { Name = "validate", Passed = true, IssueCount = 0, BlockingCount = 0, DurationMs = 1000 },
                    new() { Name = "checkov", Passed = true, IssueCount = 0, BlockingCount = 0, DurationMs = 500 },
                    new() { Name = "infracost", Passed = true, IssueCount = 0, BlockingCount = 0, DurationMs = 9 },
                ],
                Tokens = new IacAgent.Host.Recording.RunTokensDocument { DecodeMs = 40 },
            },
        };

        Assert.Equal(1500, PerformanceScore.CliMs(iterations));
        Assert.Equal(40, PerformanceScore.GenMs(iterations));
    }

    [Fact]
    public void CliMs_TwoIterations_SumsBoth()
    {
        var iterations = new IacAgent.Host.Recording.RunIterationDocument[]
        {
            Iteration(100, 0),
            Iteration(250, 0),
        };

        Assert.Equal(350, PerformanceScore.CliMs(iterations));
    }

    [Fact]
    public void GenMs_TwoIterations_SumsBoth()
    {
        var iterations = new IacAgent.Host.Recording.RunIterationDocument[]
        {
            Iteration(0, 10),
            Iteration(0, 15),
        };

        Assert.Equal(25, PerformanceScore.GenMs(iterations));
    }

    private static IacAgent.Host.Recording.RunIterationDocument Iteration(long cliMs, long decodeMs)
    {
        return new()
        {
            Gates = [new() { Name = "validate", Passed = true, IssueCount = 0, BlockingCount = 0, DurationMs = cliMs }],
            Tokens = new IacAgent.Host.Recording.RunTokensDocument { DecodeMs = decodeMs },
        };
    }

    [Fact]
    public void SPerf_ZeroTime_IsOne()
    {
        Assert.Equal(1m, PerformanceScore.SPerf(0, 0));
    }
}
