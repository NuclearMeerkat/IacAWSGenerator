using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class PerformanceScoreTests
{
    [Fact]
    public void SPerf_ThirtySecondsAndOneCycle_ScoresNearTheTop()
    {
        var score = PerformanceScore.SPerf(30_000, 0, 1);

        Assert.Equal(0.925m, score);
    }

    [Fact]
    public void SPerf_TwoMinutesAndOneCycle_IsNoticeablyLower()
    {
        var score = PerformanceScore.SPerf(120_000, 0, 1);

        Assert.Equal(0.7m, score);
    }

    [Fact]
    public void SPerf_PastTheCap_TimeTermIsZero()
    {
        Assert.Equal(0.25m, PerformanceScore.SPerf(300_000, 0, 1));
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
    public void SPerf_NoCycles_IsNull()
    {
        Assert.Null(PerformanceScore.SPerf(0, 0, 0));
    }
}
