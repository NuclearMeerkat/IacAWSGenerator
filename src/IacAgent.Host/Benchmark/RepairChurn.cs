using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>
/// How a run got to its result, rather than only where it ended up.
/// </summary>
/// <remarks>
/// <c>results.csv</c> carried the last iteration's issue counts and nothing else, so two runs that
/// both finished clean looked identical whether one passed first time or lurched 2, 6, 2, 0 on the
/// way — which is what a full run actually did on 7 December, getting worse before it recovered.
/// Repair behaviour is the one dimension on which only a profile with more than one agent can
/// differ, so it is also the dimension a comparison most needs to see.
/// </remarks>
internal static class RepairChurn
{
    /// <summary>Blocking issues after the first attempt, before any repair.</summary>
    /// <remarks>
    /// A run that starts clean and one that starts broken and recovers earn the same final score.
    /// This separates them, and it is the figure a tool or a better plan should move.
    /// </remarks>
    public static int? FirstBlocking(IReadOnlyList<RunIterationDocument> iterations)
    {
        ArgumentNullException.ThrowIfNull(iterations);
        return iterations.Count == 0 ? null : iterations[0].BlockingIssues;
    }

    /// <summary>
    /// The worst blocking count any attempt reached. Higher than the first count means an attempt
    /// made the configuration worse before it got better.
    /// </summary>
    public static int? PeakBlocking(IReadOnlyList<RunIterationDocument> iterations)
    {
        ArgumentNullException.ThrowIfNull(iterations);
        return iterations.Count == 0 ? null : iterations.Max(iteration => iteration.BlockingIssues);
    }
}
