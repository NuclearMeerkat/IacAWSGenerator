using System.Globalization;
using System.Text;

using IacAgent.Core;

namespace IacAgent.Plugins.Agents;

/// <summary>
/// The instructions an agent gets about its tools. Appended to the system prompt only when a toolbox
/// is present, never kept in the prompt files themselves.
/// </summary>
/// <remarks>
/// <para>
/// Two reasons it is generated rather than written. First, the control arm: a
/// <c>Developer.md</c> that mentioned <c>validate()</c> would ship that sentence to runs where tools
/// are off, where the model cannot act on it, and the arm would stop being a control. Second, the
/// numbers are rendered from the <see cref="ToolPolicy"/> actually in force, so a stated limit cannot
/// drift from the enforced one.
/// </para>
/// <para>
/// The host enforces what happens when a limit is reached. It cannot make a model call a tool at the
/// right moment, which is what this text is for — the two halves do not overlap.
/// </para>
/// </remarks>
internal static class ToolsText
{
    /// <summary>Builds the tool section, or an empty string when the agent has no tools.</summary>
    /// <remarks>
    /// Built from the tools the agent actually holds, so a reviewer is never told to check a draft it
    /// does not write. The finishing rule exists because in the 9 December pilot a developer with tools
    /// returned no files JSON in 6 of 23 attempts and one without tools in 0 of 22: passing the draft
    /// to a checker is easy to mistake for handing it in.
    /// </remarks>
    public static string Preamble(IAgentTools? tools)
    {
        if (tools is null || tools.Available.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.AppendLine();
        builder.AppendLine("You can call the tools below. Call one only when you need information your input does not contain.");
        builder.AppendLine("A tool answers a question. It changes nothing and submits nothing.");
        builder.AppendLine();
        foreach (var tool in tools.Available)
        {
            Describe(builder, tool, tools.Policy.MaxCalls(tool));
        }

        if (tools.Available.Contains(ToolPolicy.Names.Check, StringComparer.Ordinal))
        {
            builder.AppendLine();
            builder.AppendLine("How to finish: write every file, call check with them, fix what it reports, then give your answer in the exact format above.");
            builder.AppendLine("check submits nothing. Only your final answer is submitted, so it must contain every file you return, including the ones you passed to check.");
            builder.AppendLine("The gates run again on your answer, and that run is what accepts your work.");
        }

        builder.AppendLine();
        builder.AppendLine("Asking the same question again without changing anything returns the same answer and teaches you nothing.");
        builder.AppendLine("When a limit is reached, give your answer with the work you have.");
        return builder.ToString();
    }

    /// <summary>
    /// One line per tool, with its own advice. Deliberately not a blanket "use these sparingly":
    /// one check before answering costs under a minute and saves a whole repair iteration, so
    /// discouraging it in general would suppress the one call that pays for itself.
    /// </summary>
    private static void Describe(StringBuilder builder, string tool, int maxCalls)
    {
        var budget = maxCalls.ToString(CultureInfo.InvariantCulture);
        var line = tool switch
        {
            ToolPolicy.Names.Check =>
                $"- check(files) — run once before you answer, every time, passing every file you have written or changed this turn with its full content. Limit {budget}.",
            ToolPolicy.Names.ResourceSchema =>
                $"- resource_schema(resourceType, attribute) — use it when you are unsure whether an argument exists at the pinned provider version, instead of guessing. Limit {budget}.",
            ToolPolicy.Names.ReadProjectFile =>
                $"- read_project_file(path) — use it when a file that existed before this run decides what you should write or say. Limit {budget}.",
            _ => $"- {tool} — limit {budget}.",
        };
        builder.AppendLine(line);
    }
}
