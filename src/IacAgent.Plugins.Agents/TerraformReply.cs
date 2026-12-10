using System.Text;
using System.Text.Json;

using IacAgent.Core;

using Microsoft.Extensions.AI;

namespace IacAgent.Plugins.Agents;

internal static class TerraformReply
{
    public static string UserMessage(AgentContext context)
    {
        var builder = new StringBuilder();
        TaskText.Append(builder, context);
        var blocking = Blocking(context.GateResults);
        if (IsRevision(context, blocking))
        {
            builder.AppendLine();
            builder.AppendLine("Every gate passed. A reviewer asked for this change. Make only this change and return the files you change:");
            builder.AppendLine(context.DesignNotes!.Trim());
        }
        else
        {
            AppendDesignNotes(builder, context.DesignNotes);
        }

        if (context.GateResults is null)
        {
            return builder.ToString();
        }

        if (blocking.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Fix the cited resources. Do not add a VPC, NAT gateway, KMS key, or code-signing resource unless an issue names it.");
            builder.AppendLine("Gate issues:");
            foreach (var (gate, issue) in blocking)
            {
                builder.Append(gate).Append(' ').Append(issue.File).Append(':').Append(issue.Line).Append(' ');
                builder.Append('[').Append(issue.Severity).Append("] ").Append(issue.RuleId).Append(": ").AppendLine(issue.Message);
            }
        }

        TaskText.AppendFiles(builder, null, context.Artifact);
        AppendOtherFiles(builder, context.OtherFiles);
        return builder.ToString();
    }

    private static List<(string Gate, GateIssue Issue)> Blocking(IReadOnlyList<GateResult>? results)
    {
        return (results ?? [])
            .Where(result => !result.Passed)
            .SelectMany(result => result.Issues.Where(issue => issue.IsBlocking).Select(issue => (result.GateName, issue)))
            .ToList();
    }

    /// <summary>A repair turn with nothing blocking and a reviewer's request is the one revision a reviewer may ask for.</summary>
    private static bool IsRevision(AgentContext context, List<(string Gate, GateIssue Issue)> blocking)
    {
        return context.GateResults is not null && blocking.Count == 0 && Revision.IsRequested(context.DesignNotes);
    }

    private static void AppendDesignNotes(StringBuilder builder, string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("Design notes:");
        builder.AppendLine(notes.Trim());
    }

    private static void AppendOtherFiles(StringBuilder builder, IReadOnlyList<string>? otherFiles)
    {
        if (otherFiles is null || otherFiles.Count == 0)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("Other files:");
        foreach (var line in otherFiles)
        {
            builder.AppendLine(line);
        }
    }

    public static async Task<AgentResult> WriteAsync(
        ChatCall call,
        string systemPrompt,
        string userPrompt,
        IEnumerable<IRedactionRule> rules,
        CancellationToken cancellationToken)
    {
        var (text, tokens) = await ChatText.CompleteAsync(call, systemPrompt, userPrompt, rules, cancellationToken).ConfigureAwait(false);
        if (TryRead(text, out var files, out var assumptions))
        {
            return new AgentResult(assumptions, Files: files, Tokens: tokens);
        }

        // A call has no history, so the retry has to restate the request or the model has nothing
        // to answer. The bad reply is left out: on a long output it is the expensive part.
        var (repaired, retryTokens) = await ChatText.CompleteAsync(
            call,
            systemPrompt,
            "Your previous reply was not a files JSON object. Answer the request below again, replying with only {\"files\":[{\"path\":\"main.tf\",\"content\":\"...\"}]}.\n\n" + userPrompt,
            rules,
            cancellationToken).ConfigureAwait(false);
        tokens = tokens.Plus(retryTokens);
        if (TryRead(repaired, out files, out assumptions))
        {
            return new AgentResult(assumptions, Files: files, Tokens: tokens);
        }

        var failure = $"The developer did not return a files JSON object. Its reply: {Excerpt(text)} After the format retry: {Excerpt(repaired)}";
        return new AgentResult([], Tokens: tokens, Failed: true, FailureMessage: failure);
    }

    /// <summary>How much of each end of a reply is kept when it was not a files JSON object.</summary>
    private const int ReplyExcerpt = 300;

    /// <summary>
    /// The start and the end of a reply, on one line, with its length.
    /// </summary>
    /// <remarks>
    /// Both ends, because the start alone could not explain the pilot: a reply that began with a
    /// well-formed files object was still rejected, and what made it invalid was after the object.
    /// </remarks>
    private static string Excerpt(string text)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (line.Length == 0)
        {
            return "(empty)";
        }

        if (line.Length <= 2 * ReplyExcerpt)
        {
            return "\"" + line + "\"";
        }

        return $"began \"{line[..ReplyExcerpt]}\" … ended \"{line[^ReplyExcerpt..]}\" ({text.Length} chars)";
    }

    private static bool TryRead(string text, out IReadOnlyList<GeneratedFile> files, out IReadOnlyList<string> assumptions)
    {
        files = [];
        assumptions = [];
        var document = ChatText.ParseObject(text);
        if (document is null)
        {
            return false;
        }

        using (document)
        {
            assumptions = ReadAssumptions(document.RootElement);
            if (!document.RootElement.TryGetProperty("files", out var fileArray) || fileArray.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var parsed = new List<GeneratedFile>();
            foreach (var file in fileArray.EnumerateArray())
            {
                var path = file.TryGetProperty("path", out var pathElement) ? pathElement.GetString() : null;
                var content = file.TryGetProperty("content", out var contentElement) ? contentElement.GetString() : null;
                if (string.IsNullOrWhiteSpace(path) || content is null)
                {
                    return false;
                }

                parsed.Add(new GeneratedFile(path, content));
            }

            files = parsed;
            return parsed.Count > 0;
        }
    }

    private static IReadOnlyList<string> ReadAssumptions(JsonElement element)
    {
        if (!element.TryGetProperty("assumptions", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return array.EnumerateArray().Select(item => item.GetString()).Where(item => !string.IsNullOrWhiteSpace(item)).Cast<string>().ToList();
    }
}
