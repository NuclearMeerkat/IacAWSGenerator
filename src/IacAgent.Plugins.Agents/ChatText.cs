using System.Diagnostics;
using System.Text.Json;

using IacAgent.Core;

using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents;

internal readonly record struct ChatCall(IChatClient Client, IModelRouter Router, string ModelId, ChatOptions? Options)
{
    public static ChatCall For(IModelRouter router, ModelTier tier)
    {
        ArgumentNullException.ThrowIfNull(router);
        return new ChatCall(router.GetClient(tier), router, router.GetModelId(tier), router.CreateChatOptions());
    }

    /// <summary>
    /// The same call with the agent's tools attached, and a client that will run them.
    /// </summary>
    /// <remarks>
    /// With no tools this returns the call unchanged — not a call with an empty tool list and not a
    /// wrapped client. The arm where tools are off has to be byte-identical to the behaviour before
    /// tools existed, or it is not a control.
    /// </remarks>
    public ChatCall WithTools(IAgentTools? tools)
    {
        var functions = ToolFunctions.For(tools);
        if (functions is null)
        {
            return this;
        }

        var options = Options is null ? new ChatOptions() : Options.Clone();
        options.Tools = functions;
        return this with { Client = Client.AsBuilder().UseFunctionInvocation().Build(), Options = options };
    }
}

internal static class ChatText
{
    public static async Task<(string Text, TokenCount Tokens)> CompleteAsync(
        ChatCall call,
        string systemPrompt,
        string userPrompt,
        IEnumerable<IRedactionRule> rules,
        CancellationToken cancellationToken)
    {
        var redacted = userPrompt;
        foreach (var rule in rules)
        {
            redacted = rule.Redact(redacted);
        }

        var updates = new List<ChatResponseUpdate>();
        var clock = Stopwatch.StartNew();
        long? firstToken = null;
        await foreach (var update in call.Client.GetStreamingResponseAsync(
            [new ChatMessage(ChatRole.System, systemPrompt), new ChatMessage(ChatRole.User, redacted)],
            call.Options,
            cancellationToken).ConfigureAwait(false))
        {
            if (firstToken is null && ChatTiming.IsToken(update))
            {
                firstToken = clock.ElapsedMilliseconds;
            }

            updates.Add(update);
        }

        var response = updates.ToChatResponse();
        var input = (int)(response.Usage?.InputTokenCount ?? 0);
        var output = (int)(response.Usage?.OutputTokenCount ?? 0);
        var cost = ReadCost(response.Usage) ?? call.Router.EstimateCostUsd(call.ModelId, input, output);
        var decode = ChatTiming.DecodeMs(firstToken, clock.ElapsedMilliseconds);
        return (AnswerText(response), new TokenCount(input, output, cost, decode));
    }

    /// <summary>
    /// The text of the last assistant message that has any: the model's answer.
    /// </summary>
    /// <remarks>
    /// With tools a response holds every round trip, and <see cref="ChatResponse.Text"/> joins the text
    /// of all of them. A model that writes its files JSON beside a tool call and again as its answer
    /// produced two objects back to back, which no parser accepts: in the pilot a developer whose draft
    /// had just passed every check was recorded as giving no files. Without tools there is one message
    /// and this is the same text as before.
    /// </remarks>
    private static string AnswerText(ChatResponse response)
    {
        var answer = response.Messages.LastOrDefault(message => message.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(message.Text));
        return answer?.Text ?? response.Text ?? string.Empty;
    }

    private static decimal? ReadCost(UsageDetails? usage)
    {
        if (usage?.AdditionalCounts is not { } counts)
        {
            return null;
        }

        foreach (var pair in counts)
        {
            if (pair.Key.Equals("cost", StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    public static string ReadPrompt(string fileName)
    {
        var name = $"IacAgent.Plugins.Agents.Prompts.{fileName}";
        using var stream = typeof(ChatText).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Prompt '{fileName}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string StripFence(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstNewLine = trimmed.IndexOf('\n');
        var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewLine < 0 || lastFence <= firstNewLine)
        {
            return trimmed;
        }

        return trimmed[(firstNewLine + 1)..lastFence].Trim();
    }

    public static JsonDocument? ParseObject(string text)
    {
        try
        {
            var document = JsonDocument.Parse(StripFence(text));
            return document.RootElement.ValueKind == JsonValueKind.Object ? document : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
