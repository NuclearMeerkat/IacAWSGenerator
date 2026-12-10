using System.Text;
using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Trio;

/// <summary>Turns a prompt into requirements JSON, then revises it from the user's answers.</summary>
internal sealed class OrchestratorAgent(IModelRouter router, IEnumerable<IRedactionRule> rules, IUserInteraction interaction) : IAgent
{
    private const int MaxClarificationRounds = 3;

    /// <summary>Marks an assumption that came from the decide call in auto mode.</summary>
    internal const string DecidedWithoutAPerson = "Decided without a person: ";
    private static readonly string[] TextPropertyNames = ["question", "text", "assumption", "message", "content"];
    private readonly string _prompt = ChatText.ReadPrompt("Orchestrator.md");

    /// <inheritdoc />
    public string Name => KnownGates.Orchestrator;

    /// <inheritdoc />
    public AgentRole Role => AgentRole.Orchestrator;

    /// <inheritdoc />
    public async Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var call = ChatCall.For(router, ModelTier.Strong).WithTools(context.Tools);
        var systemPrompt = _prompt + ToolsText.Preamble(context.Tools);
        var conversation = new List<Exchange>();
        var assumed = new List<string>();
        var unanswered = false;
        var tokens = new TokenCount(0, 0);
        OrchestratorReply? reply = null;

        // Reviewing an attempt gets one round, not three. The opening dialogue is where a
        // conversation belongs; mid-run the user is waiting on a result and may have walked away.
        var rounds = context.GateResults is null ? MaxClarificationRounds : 1;
        for (var round = 0; round <= rounds; round++)
        {
            var finalRound = round == rounds;
            var asked = await AskModelAsync(call, systemPrompt, BuildFollowUpPrompt(context, conversation, finalRound), cancellationToken).ConfigureAwait(false);
            tokens = tokens.Plus(asked.Tokens);
            if (asked.Reply is null)
            {
                return new AgentResult([], Tokens: tokens, Failed: true, FailureMessage: "The orchestrator did not return JSON.");
            }

            reply = asked.Reply;
            if (reply.Questions.Count == 0)
            {
                break;
            }

            if (context.AutoApprove || finalRound)
            {
                assumed.AddRange(reply.Questions);
                break;
            }

            var answers = await AskUserAsync(reply.Advice, reply.Questions, cancellationToken).ConfigureAwait(false);
            conversation.AddRange(answers.Exchanges);
            if (answers.Unanswered.Count > 0)
            {
                unanswered = true;
                assumed.AddRange(answers.Unanswered);
                break;
            }

            if (answers.AllEmpty)
            {
                break;
            }
        }

        if (reply!.NeedsHuman && context.AutoApprove)
        {
            var decided = await AskModelAsync(call, systemPrompt, BuildDecidePrompt(context, conversation, reply), cancellationToken).ConfigureAwait(false);
            tokens = tokens.Plus(decided.Tokens);
            reply = decided.Reply is null ? reply : MarkDecided(reply, decided.Reply);
        }

        return Finish(context, reply, conversation, assumed, unanswered, tokens);
    }

    /// <summary>
    /// The second chance an auto-mode run gets before a decision stops it.
    /// </summary>
    /// <remarks>
    /// In auto mode nobody can answer, so a decision flagged for a person is still a decision this
    /// agent has to take. A prompt rule saying so was not enough: in the pilot a review set needsHuman
    /// over a missing archive and ended the run. A call has no history, so the decision it flagged is
    /// restated here.
    /// </remarks>
    /// <summary>
    /// Labels what the decide call added, so run.json shows when a decision was taken for want of a
    /// person. The label is the host's, not the model's: when the prompt suggested the phrase, the
    /// model put it on ordinary review decisions too, and the record could no longer tell them apart.
    /// </summary>
    private static OrchestratorReply MarkDecided(OrchestratorReply flagged, OrchestratorReply decided)
    {
        var earlier = flagged.Assumptions.ToHashSet(StringComparer.Ordinal);
        var marked = decided.Assumptions
            .Select(assumption => earlier.Contains(assumption) || assumption.StartsWith(DecidedWithoutAPerson, StringComparison.Ordinal)
                ? assumption
                : DecidedWithoutAPerson + assumption)
            .ToList();
        return decided with { Assumptions = marked };
    }

    private static string BuildDecidePrompt(AgentContext context, IReadOnlyList<Exchange> conversation, OrchestratorReply flagged)
    {
        var builder = new StringBuilder(BuildFollowUpPrompt(context, conversation, finalRound: true));
        builder.AppendLine().AppendLine("Decide yourself: true");
        if (flagged.Questions.Count > 0)
        {
            builder.AppendLine("The decision you left for a person:");
            foreach (var question in flagged.Questions)
            {
                builder.Append("- ").AppendLine(question);
            }
        }

        return builder.ToString();
    }

    private async Task<ModelTurn> AskModelAsync(ChatCall call, string systemPrompt, string user, CancellationToken cancellationToken)
    {
        var (text, tokens) = await ChatText.CompleteAsync(call, systemPrompt, user, rules, cancellationToken).ConfigureAwait(false);
        var reply = ReadReply(text);
        if (reply is not null)
        {
            return new ModelTurn(reply, tokens);
        }

        // No history between calls: the retry restates the input, without the bad reply.
        (text, var retryTokens) = await ChatText.CompleteAsync(
            call,
            systemPrompt,
            "Your previous reply was not the requirements JSON object. Answer the input below again, replying with only that object.\n\n" + user,
            rules,
            cancellationToken).ConfigureAwait(false);
        return new ModelTurn(ReadReply(text), tokens.Plus(retryTokens));
    }

    private async Task<UserRound> AskUserAsync(string advice, IReadOnlyList<string> questions, CancellationToken cancellationToken)
    {
        var exchanges = new List<Exchange>();
        for (var index = 0; index < questions.Count; index++)
        {
            var answer = await interaction.AskAsync(ShownQuestion(advice, questions[index], index), cancellationToken).ConfigureAwait(false);
            if (answer is null)
            {
                return new UserRound(exchanges, questions.Skip(index).ToList(), false);
            }

            exchanges.Add(new Exchange(questions[index], answer.Trim()));
        }

        var allEmpty = exchanges.Count > 0 && exchanges.All(exchange => exchange.Answer.Length == 0);
        return new UserRound(exchanges, [], allEmpty);
    }

    private static string ShownQuestion(string advice, string question, int index)
    {
        if (index != 0 || string.IsNullOrWhiteSpace(advice))
        {
            return question;
        }

        return advice.Trim() + Environment.NewLine + Environment.NewLine + question;
    }

    private static string BuildFollowUpPrompt(AgentContext context, IReadOnlyList<Exchange> conversation, bool finalRound)
    {
        var builder = new StringBuilder();
        TaskText.Append(builder, context);
        AppendReview(builder, context);
        if (conversation.Count > 0)
        {
            builder.AppendLine().AppendLine("Conversation so far:");
            foreach (var exchange in conversation)
            {
                builder.Append("User was asked \"").Append(exchange.Question).Append("\" and answered \"").Append(exchange.Answer).AppendLine("\".");
            }
        }

        if (finalRound)
        {
            builder.AppendLine().AppendLine("Final round: true");
        }

        return builder.ToString();
    }

    /// <summary>
    /// What an attempt produced, when there has been one.
    /// </summary>
    /// <remarks>
    /// Gate results are the signal that this is a review rather than an opening: nothing can have
    /// been checked before something was written. The orchestrator is the only agent that sees these
    /// alongside the assumptions and the configuration, which is what lets it judge whether the plan
    /// is wrong rather than merely unfinished.
    /// </remarks>
    private static void AppendReview(StringBuilder builder, AgentContext context)
    {
        if (context.GateResults is null)
        {
            return;
        }

        builder.AppendLine().AppendLine("Review: true");
        builder.AppendLine();
        builder.AppendLine("What the checks said:");
        foreach (var result in context.GateResults)
        {
            builder.Append("- ").Append(result.GateName).Append(result.Passed ? ": passed" : ": failed").AppendLine();
            foreach (var issue in result.Issues.Where(issue => issue.IsBlocking))
            {
                builder.Append("    ").Append(issue.File).Append(':').Append(issue.Line).Append(' ');
                builder.Append(issue.RuleId).Append(": ").AppendLine(issue.Message);
            }
        }

        if (context.Assumptions is { Count: > 0 })
        {
            builder.AppendLine().AppendLine("Assumed so far:");
            foreach (var assumption in context.Assumptions)
            {
                builder.Append("- ").AppendLine(assumption);
            }
        }

        if (context.Artifact is not null)
        {
            builder.AppendLine().AppendLine("The configuration as it stands:");
            foreach (var file in context.Artifact.Files)
            {
                builder.AppendLine().Append("File ").Append(file.RelativePath).AppendLine(":");
                builder.AppendLine(file.Content);
            }
        }
    }

    private static AgentResult Finish(
        AgentContext context,
        OrchestratorReply reply,
        IReadOnlyList<Exchange> conversation,
        IReadOnlyList<string> assumed,
        bool unanswered,
        TokenCount tokens)
    {
        var assumptions = new List<string>(reply.Assumptions);
        assumptions.AddRange(conversation.Select(exchange => $"User was asked \"{exchange.Question}\" and answered \"{exchange.Answer}\"."));
        assumptions.AddRange(assumed.Select(question => $"Assumed a default for: {question}"));
        if (string.Equals(reply.Scope, "out", StringComparison.OrdinalIgnoreCase))
        {
            var sentence = string.IsNullOrWhiteSpace(reply.Decline)
                ? "This tool writes AWS infrastructure, and the request does not ask for any."
                : reply.Decline.Trim();
            return new AgentResult(assumptions, Tokens: tokens, FailureMessage: sentence, Declined: true);
        }

        if (string.Equals(reply.Scope, "partial", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(reply.Decline))
        {
            assumptions.Add("Not built, because it is not AWS infrastructure: " + reply.Decline.Trim());
        }

        if (reply.NeedsHuman && (context.AutoApprove || unanswered))
        {
            return new AgentResult(assumptions, reply.Requirements, Tokens: tokens, NeedsHuman: true, FailureMessage: "A decision needs a person.", Briefs: reply.Briefs);
        }

        return new AgentResult(assumptions, reply.Requirements, Tokens: tokens, Briefs: reply.Briefs);
    }

    private static OrchestratorReply? ReadReply(string text)
    {
        using var document = ChatText.ParseObject(text);
        if (document is null)
        {
            return null;
        }

        var root = document.RootElement;
        var requirements = root.TryGetProperty("requirements", out var body) ? body.GetRawText() : root.GetRawText();
        var advice = root.TryGetProperty("advice", out var adviceElement) && adviceElement.ValueKind == JsonValueKind.String
            ? adviceElement.GetString() ?? string.Empty
            : string.Empty;
        return new OrchestratorReply(
            ReadStrings(root, "assumptions"),
            ReadStrings(root, "questions"),
            advice,
            ReadNeedsHuman(root),
            requirements,
            ReadString(root, "scope") ?? "in",
            ReadString(root, "decline") ?? string.Empty,
            ReadBriefs(root));
    }

    private static string? ReadString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static IReadOnlyDictionary<string, string> ReadBriefs(JsonElement root)
    {
        if (!root.TryGetProperty("briefs", out var briefs) || briefs.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in briefs.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                map[property.Name] = property.Value.GetString()!.Trim();
            }
        }

        return map;
    }

    private static bool ReadNeedsHuman(JsonElement element)
    {
        return element.TryGetProperty("needsHuman", out var flag) && flag.ValueKind == JsonValueKind.True;
    }

    private static List<string> ReadStrings(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return array.EnumerateArray().Select(ReadText).Where(item => !string.IsNullOrWhiteSpace(item)).Cast<string>().ToList();
    }

    private static string? ReadText(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            return item.GetString();
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in TextPropertyNames)
        {
            if (item.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
            {
                return property.GetString();
            }
        }

        foreach (var property in item.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }

        return null;
    }

    private sealed record Exchange(string Question, string Answer);

    private sealed record OrchestratorReply(
        IReadOnlyList<string> Assumptions,
        IReadOnlyList<string> Questions,
        string Advice,
        bool NeedsHuman,
        string Requirements,
        string Scope,
        string Decline,
        IReadOnlyDictionary<string, string> Briefs);

    private sealed record ModelTurn(OrchestratorReply? Reply, TokenCount Tokens);

    private sealed record UserRound(IReadOnlyList<Exchange> Exchanges, IReadOnlyList<string> Unanswered, bool AllEmpty);
}
