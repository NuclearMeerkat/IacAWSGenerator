using System.Text;

using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Trio;

/// <summary>Summarizes advisory Checkov findings. It cannot change the gate outcome.</summary>
internal sealed class SecurityReviewerAgent(IModelRouter router, IEnumerable<IRedactionRule> rules) : IAgent
{
    private readonly string _prompt = ChatText.ReadPrompt("SecurityReviewer.md");

    /// <inheritdoc />
    public string Name => "security-reviewer";

    /// <inheritdoc />
    public AgentRole Role => AgentRole.Reviewer;

    /// <inheritdoc />
    public async Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var findings = (context.GateResults ?? [])
            .SelectMany(result => result.Issues)
            .Where(issue => !issue.IsBlocking)
            .ToList();
        if (findings.Count == 0)
        {
            return new AgentResult([]);
        }

        var builder = new StringBuilder();
        TaskText.Append(builder, context);
        AppendConfiguration(builder, context.Artifact);
        builder.AppendLine();
        builder.AppendLine("Advisory findings:");
        foreach (var issue in findings)
        {
            builder.Append(issue.File).Append(':').Append(issue.Line).Append(' ').Append(issue.RuleId).Append(": ").AppendLine(issue.Message);
        }

        var (text, tokens) = await ChatText.CompleteAsync(
            ChatCall.For(router, ModelTier.Cheap).WithTools(context.Tools),
            _prompt + ToolsText.Preamble(context.Tools),
            builder.ToString(),
            rules,
            cancellationToken).ConfigureAwait(false);
        var trimmed = text.Trim();
        return new AgentResult([], Review: trimmed, Tokens: tokens, RequestsRevision: trimmed.StartsWith("REVISE:", StringComparison.Ordinal));
    }

    private static void AppendConfiguration(StringBuilder builder, Artifact? artifact)
    {
        if (artifact is null || artifact.Files.Count == 0)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("Configuration:");
        foreach (var file in artifact.Files)
        {
            builder.AppendLine();
            builder.Append("File ").Append(file.RelativePath).AppendLine(":");
            builder.AppendLine(file.Content);
        }
    }
}
