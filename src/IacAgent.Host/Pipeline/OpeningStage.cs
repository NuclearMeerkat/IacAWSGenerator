using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Tools;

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
        Func<IAgent, IAgentTools?> toolsFor,
        CancellationToken cancellationToken)
    {
        string? requirements = null;
        var briefs = new Dictionary<string, string>(StringComparer.Ordinal);
        var tokens = new TokenCount(0, 0);
        foreach (var agent in profile.Agents.Where(agent => agent.Role == AgentRole.Orchestrator))
        {
            logger.LogInformation("Running agent {Agent}.", agent.Name);
            var result = await agent.RunAsync(
                new AgentContext(request.Prompt, request.AutoApprove, requirements, Assumptions: assumptions.ToList(), Tools: toolsFor(agent)),
                cancellationToken).ConfigureAwait(false);
            assumptions.AddRange(result.Assumptions);
            tokens = Add(tokens, result.Tokens);
            if (result.Briefs is not null)
            {
                foreach (var pair in result.Briefs)
                {
                    briefs[pair.Key] = pair.Value;
                }
            }

            if (result.Declined)
            {
                return new Opening(requirements, tokens, OpeningKind.Declined, result.FailureMessage) { Briefs = briefs };
            }

            if (result.Failed)
            {
                assumptions.Add(result.FailureMessage ?? "The orchestrator failed.");
                return new Opening(requirements, tokens, OpeningKind.Failed, result.FailureMessage) { Briefs = briefs };
            }

            if (result.NeedsHuman)
            {
                return new Opening(requirements, tokens, OpeningKind.NeedsHuman, result.FailureMessage) { Briefs = briefs };
            }

            if (!string.IsNullOrWhiteSpace(result.RequirementsJson))
            {
                requirements = result.RequirementsJson;
            }
        }

        return new Opening(requirements, tokens, OpeningKind.Continue, null) { Briefs = briefs };
    }

    /// <summary>Collects the advisors' notes. Advice adds no resources the requirements leave out.</summary>
    public async Task<Advised> RunAdvisorsAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string? requirements,
        List<string> assumptions,
        TokenCount tokens,
        Func<IAgent, IAgentTools?> toolsFor,
        IReadOnlyDictionary<string, string> briefs,
        CancellationToken cancellationToken)
    {
        var notes = new List<string>();
        foreach (var agent in profile.Agents.Where(agent => agent.Role == AgentRole.Advisor))
        {
            logger.LogInformation("Running agent {Agent}.", agent.Name);
            var result = await agent.RunAsync(
                new AgentContext(
                    request.Prompt,
                    request.AutoApprove,
                    requirements,
                    Assumptions: assumptions.ToList(),
                    Brief: briefs.TryGetValue(agent.Name, out var brief) ? brief : null,
                    Tools: toolsFor(agent)),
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
    Declined,
}

internal sealed record Opening(string? Requirements, TokenCount Tokens, OpeningKind Kind, string? FailureMessage)
{
    public IReadOnlyDictionary<string, string> Briefs { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}

internal sealed record Advised(string? Requirements, string? DesignNotes, TokenCount Tokens);
