using IacAgent.Core;
using IacAgent.Host.Configuration;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>Runs the agents that come before any Terraform exists: the orchestrator, then the advisors.</summary>
internal sealed class OpeningStage(ILogger logger)
{
    /// <summary>Asks every orchestrator in the profile for requirements.</summary>
    public async Task<Opening> RunOrchestratorsAsync(
        PipelineProfile profile,
        GenerateRequest request,
        List<string> assumptions,
        CancellationToken cancellationToken)
    {
        string? requirements = null;
        var tokens = new TokenCount(0, 0);
        foreach (var agent in profile.Agents.Where(agent => agent.Role == AgentRole.Orchestrator))
        {
            logger.LogInformation("Running agent {Agent}.", agent.Name);
            var result = await agent.RunAsync(
                new AgentContext(request.Prompt, request.AutoApprove, requirements, Assumptions: assumptions.ToList()),
                cancellationToken).ConfigureAwait(false);
            assumptions.AddRange(result.Assumptions);
            tokens = Add(tokens, result.Tokens);
            if (result.Failed)
            {
                assumptions.Add(result.FailureMessage ?? "The orchestrator failed.");
                return new Opening(requirements, tokens, OpeningKind.Failed, result.FailureMessage);
            }

            if (result.NeedsHuman)
            {
                return new Opening(requirements, tokens, OpeningKind.NeedsHuman, result.FailureMessage);
            }

            if (!string.IsNullOrWhiteSpace(result.RequirementsJson))
            {
                requirements = result.RequirementsJson;
            }
        }

        return new Opening(requirements, tokens, OpeningKind.Continue, null);
    }

    /// <summary>Collects the advisors' notes. Advice adds no resources the requirements leave out.</summary>
    public async Task<Advised> RunAdvisorsAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string? requirements,
        List<string> assumptions,
        TokenCount tokens,
        CancellationToken cancellationToken)
    {
        var notes = new List<string>();
        foreach (var agent in profile.Agents.Where(agent => agent.Role == AgentRole.Advisor))
        {
            logger.LogInformation("Running agent {Agent}.", agent.Name);
            var result = await agent.RunAsync(
                new AgentContext(request.Prompt, request.AutoApprove, requirements, Assumptions: assumptions.ToList()),
                cancellationToken).ConfigureAwait(false);
            assumptions.AddRange(result.Assumptions);
            tokens = Add(tokens, result.Tokens);
            if (!string.IsNullOrWhiteSpace(result.Review))
            {
                notes.Add(result.Review.Trim());
            }
        }

        return new Advised(requirements, notes.Count == 0 ? null : string.Join("\n\n", notes), tokens);
    }

    private static TokenCount Add(TokenCount current, TokenCount? addition)
    {
        return addition is null ? current : current.Plus(addition);
    }
}

internal enum OpeningKind
{
    Continue,
    NeedsHuman,
    Failed,
}

internal sealed record Opening(string? Requirements, TokenCount Tokens, OpeningKind Kind, string? FailureMessage);

internal sealed record Advised(string? Requirements, string? DesignNotes, TokenCount Tokens);
