using System.Text;

using IacAgent.Core;

namespace IacAgent.Plugins.Agents;

/// <summary>
/// The opening of every agent's user message: the mode, the user's own words, the orchestrator's
/// reading of them, and this agent's task.
/// </summary>
internal static class TaskText
{
    /// <summary>Appends the mode line and the task, in that order.</summary>
    /// <remarks>
    /// The prompt and the requirements are both sent, never one or the other. A summary and a list of
    /// resource names cannot carry the exact routes, field names and prohibitions a request may
    /// contain, so an agent given only the requirements is working from whatever survived the
    /// summary. The requirements add to the prompt; the brief adds to both.
    /// </remarks>
    public static void Append(StringBuilder builder, AgentContext context)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(context);
        builder.Append("Mode: ").AppendLine(context.AutoApprove ? "auto" : "interactive").AppendLine();
        builder.AppendLine("Request:");
        builder.AppendLine(context.Prompt);
        AppendSection(builder, "Requirements:", context.RequirementsJson);
        AppendSection(builder, "Your task:", context.Brief);
        AppendExisting(builder, context.Existing);
    }

    /// <summary>Builds the mode line and the task on their own, for an agent that needs nothing else.</summary>
    public static string Describe(AgentContext context)
    {
        var builder = new StringBuilder();
        Append(builder, context);
        return builder.ToString();
    }

    /// <summary>Writes each file under a "File path:" line. Nothing when there are no files.</summary>
    public static void AppendFiles(StringBuilder builder, string? heading, Artifact? artifact)
    {
        if (artifact is null || artifact.Files.Count == 0)
        {
            return;
        }

        if (heading is not null)
        {
            builder.AppendLine();
            builder.AppendLine(heading);
        }

        foreach (var file in artifact.Files)
        {
            builder.AppendLine();
            builder.Append("File ").Append(file.RelativePath).AppendLine(":");
            builder.AppendLine(file.Content);
        }
    }

    private static void AppendSection(StringBuilder builder, string heading, string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine(heading);
        builder.AppendLine(body.Trim());
    }

    private static void AppendExisting(StringBuilder builder, ExistingConfiguration? existing)
    {
        if (existing is null || existing.IsEmpty)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("This directory already held Terraform before this run. Use what is there.");
        builder.AppendLine("Do not restate a resource that is already declared. Do not remove one.");
        foreach (var address in existing.Resources)
        {
            builder.Append("  ").Append(address);
            builder.AppendLine(existing.Named.Contains(address, StringComparer.Ordinal) ? "  (named in the request)" : string.Empty);
        }
    }
}
