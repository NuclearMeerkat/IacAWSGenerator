using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Configuration;
using IacAgent.Host.Redaction;
using IacAgent.Host.Tools;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>What the reviewers said after a passing attempt, and whether one of them asked for another pass.</summary>
/// <param name="Requests">
/// Only the reviews that asked for a revision. The others are summaries for review.md; sent to the
/// developer they read as a list of advisory findings to fix, which is how a design grows resources
/// nobody asked for.
/// </param>
internal sealed record ReviewRound(TokenCount Tokens, bool RequestsRevision, string Notes, string Requests);

/// <summary>
/// Runs every reviewer after the gates, including when there is nothing advisory to show. A reviewer
/// can ask for one more developer pass. It cannot accept the run.
/// </summary>
internal sealed class PostGateReview(
    ILogger logger,
    IReadOnlyList<IRedactionRule> rules,
    IProcessRunner processRunner,
    IReadOnlyList<IGate> gates)
{
    private readonly Redactor _redactor = new(rules);

    public async Task<ReviewRound> RunAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string directory,
        string? requirements,
        IReadOnlyList<GeneratedFile> files,
        IReadOnlyList<GateResult> results,
        IReadOnlyDictionary<string, string>? briefs,
        CancellationToken cancellationToken)
    {
        var reviewers = profile.Agents.Where(agent => agent.Role == AgentRole.Reviewer).ToList();
        if (reviewers.Count == 0)
        {
            return new ReviewRound(new TokenCount(0, 0), false, string.Empty, string.Empty);
        }

        var shown = await WithTrivyAsync(request, directory, results, cancellationToken).ConfigureAwait(false);
        var tokens = new TokenCount(0, 0);
        var notes = new List<string>();
        var requests = new List<string>();
        foreach (var reviewer in reviewers)
        {
            logger.LogInformation("Running agent {Agent}.", reviewer.Name);
            var result = await reviewer.RunAsync(Context(request, directory, requirements, files, shown, briefs, reviewer), cancellationToken).ConfigureAwait(false);
            tokens = result.Tokens is null ? tokens : tokens.Plus(result.Tokens);
            if (!string.IsNullOrWhiteSpace(result.Review))
            {
                notes.Add(result.Review.Trim());
                if (result.RequestsRevision)
                {
                    requests.Add(result.Review.Trim());
                }
            }
        }

        var text = string.Join("\n\n", notes);
        if (text.Length > 0)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "review.md"), _redactor.Redact(text), cancellationToken).ConfigureAwait(false);
        }

        return new ReviewRound(tokens, requests.Count > 0, text, string.Join("\n\n", requests));
    }

    private AgentContext Context(
        GenerateRequest request,
        string directory,
        string? requirements,
        IReadOnlyList<GeneratedFile> files,
        IReadOnlyList<GateResult> results,
        IReadOnlyDictionary<string, string>? briefs,
        IAgent reviewer)
    {
        briefs ??= new Dictionary<string, string>(StringComparer.Ordinal);
        return new AgentContext(
            request.Prompt,
            request.AutoApprove,
            requirements,
            new Artifact(directory, files),
            results,
            DesignNotes: null,
            Existing: request.Existing,
            Brief: briefs.TryGetValue(reviewer.Name, out var brief) ? brief : null,
            Tools: RoleTools.Create(reviewer, request, directory, gates, processRunner, UsageLoad.FromRequirements(requirements)));
    }

    private async Task<IReadOnlyList<GateResult>> WithTrivyAsync(
        GenerateRequest request,
        string directory,
        IReadOnlyList<GateResult> results,
        CancellationToken cancellationToken)
    {
        if (!request.RevealTrivy)
        {
            return results;
        }

        try
        {
            var scan = await processRunner.RunAsync(
                "trivy",
                ["config", "--format", "json", "--quiet", "--skip-check-update", "--exit-code", "0", "--skip-dirs", ".iacagent", "."],
                directory,
                cancellationToken).ConfigureAwait(false);
            var issues = TrivyAdvisory.Read(scan.StandardOutput);
            if (issues.Count == 0)
            {
                return results;
            }

            logger.LogInformation("Showing {Count} advisory Trivy findings to the security reviewer.", issues.Count);
            return results.Append(new GateResult("trivy", true, issues)).ToList();
        }
        catch (InvalidOperationException exception)
        {
            logger.LogInformation("Trivy was not shown to the reviewer: {Reason}", exception.Message);
            return results;
        }
    }
}
