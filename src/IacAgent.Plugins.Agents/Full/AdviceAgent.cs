using System.Text;

using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Full;

/// <summary>Calls one model tier and returns the reply as design notes.</summary>
internal class AdviceAgent(
    IModelRouter router,
    IEnumerable<IRedactionRule> rules,
    string name,
    string promptFile,
    ModelTier tier,
    AgentRole role = AgentRole.Advisor) : IAgent
{
    private readonly string _prompt = ChatText.ReadPrompt(promptFile);

    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    public AgentRole Role => role;

    /// <inheritdoc />
    public async Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (text, tokens) = await ChatText.CompleteAsync(
            ChatCall.For(router, tier).WithTools(context.Tools),
            _prompt + ToolsText.Preamble(context.Tools),
            Message(context),
            rules,
            cancellationToken).ConfigureAwait(false);
        var trimmed = text.Trim();
        return new AgentResult([], Review: trimmed, Tokens: tokens, RequestsRevision: Revision.IsRequested(trimmed));
    }

    /// <summary>
    /// The task, plus the written configuration when there is one. An advisor runs before any Terraform
    /// exists and gets the task alone; a reviewer runs after, and a cost review of files it cannot read
    /// is a guess that can still ask for a revision.
    /// </summary>
    private static string Message(AgentContext context)
    {
        var builder = new StringBuilder();
        TaskText.Append(builder, context);
        TaskText.AppendFiles(builder, "Configuration:", context.Artifact);
        AppendCostIssues(builder, context.GateResults);
        return builder.ToString();
    }

    /// <summary>What the cost gate said, when it ran (only with --budget).</summary>
    private static void AppendCostIssues(StringBuilder builder, IReadOnlyList<GateResult>? results)
    {
        var issues = (results ?? [])
            .Where(result => string.Equals(result.GateName, KnownGates.Infracost, StringComparison.Ordinal))
            .SelectMany(result => result.Issues)
            .ToList();
        if (issues.Count == 0)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("Cost check:");
        foreach (var issue in issues)
        {
            builder.Append(issue.RuleId).Append(": ").AppendLine(issue.Message);
        }
    }
}
