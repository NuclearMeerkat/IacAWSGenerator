using IacAgent.Host.Benchmark;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Tests.Benchmark;

/// <summary>
/// results.csv carried only the last iteration's counts, so a run that passed first time and one
/// that went 2, 6, 2, 0 looked identical. The second is what a full run actually did on
/// 7 December, getting worse before it recovered.
/// </summary>
public sealed class RepairChurnTests
{
    [Fact]
    public void FirstBlocking_IsTheCountBeforeAnyRepair()
    {
        var iterations = Iterations(2, 6, 2, 0);

        Assert.Equal(2, RepairChurn.FirstBlocking(iterations));
    }

    /// <summary>
    /// A peak above the first count means an attempt made the configuration worse. That is the
    /// signal a re-planner should remove, and it was invisible before.
    /// </summary>
    [Fact]
    public void PeakBlocking_ShowsAnAttemptThatMadeThingsWorse()
    {
        var iterations = Iterations(2, 6, 2, 0);

        Assert.Equal(6, RepairChurn.PeakBlocking(iterations));
    }

    [Fact]
    public void FirstAndPeak_AgreeWhenNoAttemptMadeThingsWorse()
    {
        var iterations = Iterations(3, 1, 0);

        Assert.Equal(3, RepairChurn.FirstBlocking(iterations));
        Assert.Equal(3, RepairChurn.PeakBlocking(iterations));
    }

    /// <summary>A run that passed first time is now distinguishable from one that recovered.</summary>
    [Fact]
    public void FirstAndPeak_AreZeroWhenTheFirstAttemptPassed()
    {
        var iterations = Iterations(0);

        Assert.Equal(0, RepairChurn.FirstBlocking(iterations));
        Assert.Equal(0, RepairChurn.PeakBlocking(iterations));
    }

    /// <summary>
    /// No iterations means the run stopped before anything was checked. An empty cell says that;
    /// a zero would claim the first attempt was clean.
    /// </summary>
    [Fact]
    public void NoIterations_IsNullRatherThanZero()
    {
        Assert.Null(RepairChurn.FirstBlocking([]));
        Assert.Null(RepairChurn.PeakBlocking([]));
    }

    private static IReadOnlyList<RunIterationDocument> Iterations(params int[] blocking)
    {
        return blocking.Select((count, index) => new RunIterationDocument
        {
            Index = index + 1,
            Gates = [],
            Tokens = new RunTokensDocument(),
            BlockingIssues = count,
        }).ToList();
    }
}
