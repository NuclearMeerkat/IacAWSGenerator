using IacAgent.Core;
using IacAgent.Host.Configuration;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>
/// Lets the orchestrator look at what an attempt produced, between iterations.
/// </summary>
/// <remarks>
/// <para>
/// Two jobs, and the second is the one that matters for every automated run. It may take a decision
/// to the user, rarely; and it may revise the requirements, which happens in auto mode too, where no
/// question can reach anybody.
/// </para>
/// <para>
/// This is the first mechanism in the pipeline that a profile with an orchestrator has and a lone
/// developer structurally cannot: something other than the author of the code can conclude that the
/// plan is wrong. On 7 December a full run went 2, 6, 2, 0 blocking issues across four iterations
/// with nothing able to step back.
/// </para>
/// </remarks>
internal sealed class OrchestratorReview(ILogger logger, int maxQuestionRounds)
{
    private int _questionRounds;

    /// <summary>What a review concluded.</summary>
    /// <param name="Requirements">The plan to use from here, revised or unchanged.</param>
    /// <param name="Tokens">What the review cost.</param>
    /// <param name="NeedsHuman">True when the orchestrator will not decide and nobody answered.</param>
    internal sealed record Verdict(string? Requirements, TokenCount Tokens, bool NeedsHuman);

    /// <summary>
    /// Whether a review is worth a call. Skipped unless something changed that it could act on,
    /// because an extra <see cref="ModelTier.Strong"/> call per iteration is not free and a review
    /// with nothing new to read would only restate the plan.
    /// </summary>
    public static bool Warranted(int repairs, IReadOnlyList<GateResult> results, bool newAssumptions, bool revisionAsked)
    {
        ArgumentNullException.ThrowIfNull(results);

        // Never on the first attempt: the orchestrator has just run and has seen nothing since.
        return repairs > 0
            && (results.Any(result => !result.Passed) || newAssumptions || revisionAsked);
    }

    /// <summary>Asks the orchestrator to look at the attempt, or returns the plan unchanged.</summary>
    public async Task<Verdict> RunAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string? requirements,
        Artifact artifact,
        IReadOnlyList<GateResult> results,
        List<string> assumptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(assumptions);
        var orchestrator = profile.Agents.FirstOrDefault(agent => agent.Role == AgentRole.Orchestrator);
        if (orchestrator is null)
        {
            return new Verdict(requirements, new TokenCount(0, 0), false);
        }

        // Interactive runs get a bounded number of question rounds across the whole run, not per
        // iteration. Past that the review still runs; it simply decides for itself.
        var mayAsk = !request.AutoApprove && _questionRounds < maxQuestionRounds;
        logger.LogInformation("Reviewing the attempt with {Agent}.", orchestrator.Name);
        var result = await orchestrator.RunAsync(
            new AgentContext(
                request.Prompt,
                AutoApprove: request.AutoApprove || !mayAsk,
                requirements,
                artifact,
                results,
                Existing: request.Existing,
                Assumptions: assumptions.ToList()),
            cancellationToken).ConfigureAwait(false);

        if (mayAsk)
        {
            _questionRounds++;
        }

        var tokens = result.Tokens ?? new TokenCount(0, 0);
        if (result.Failed)
        {
            // A failed review is not a failed run. The plan that got here is still the plan.
            logger.LogWarning("The review did not return a plan: {Reason}", result.FailureMessage);
            return new Verdict(requirements, tokens, false);
        }

        // The review is shown the assumptions so far and the model restates them in its reply, so
        // only what is actually new is kept. Appending the whole set each time would make the log
        // grow by its own length every iteration, which was the first thing a real run showed.
        var known = assumptions.ToHashSet(StringComparer.Ordinal);
        assumptions.AddRange(result.Assumptions.Where(assumption => known.Add(assumption)));
        var revised = string.IsNullOrWhiteSpace(result.RequirementsJson) ? requirements : result.RequirementsJson;
        if (!string.Equals(revised, requirements, StringComparison.Ordinal))
        {
            logger.LogInformation("The plan changed after the review.");
        }

        return new Verdict(revised, tokens, result.NeedsHuman);
    }
}
