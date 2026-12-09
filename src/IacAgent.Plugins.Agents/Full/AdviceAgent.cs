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
            TaskText.Describe(context),
            rules,
            cancellationToken).ConfigureAwait(false);
        var trimmed = text.Trim();
        var revise = trimmed.StartsWith("REVISE:", StringComparison.Ordinal);
        return new AgentResult([], Review: trimmed, Tokens: tokens, RequestsRevision: revise);
    }
}
