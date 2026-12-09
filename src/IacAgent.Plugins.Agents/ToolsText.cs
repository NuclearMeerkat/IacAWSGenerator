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
    public static string Preamble(IAgentTools? tools)
    {
        if (tools is null || tools.Available.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.AppendLine();
        builder.AppendLine("You can run the project's own checkers before you answer. They report; they decide nothing.");
        builder.AppendLine("The same checks run again after you answer, and that run is what accepts your work.");
        builder.AppendLine();
        builder.AppendLine("Write the whole configuration first, then check it. Do not check a draft you have not finished.");
        builder.AppendLine();
        foreach (var tool in tools.Available)
        {
            Describe(builder, tool, tools.Policy.MaxCalls(tool));
        }

        builder.AppendLine();
        builder.AppendLine("Asking the same question again without changing anything returns the same answer and teaches you nothing.");
        builder.AppendLine("When a limit is reached, answer with the work you have. The gates will check it.");
        return builder.ToString();
    }

    /// <summary>
    /// One line per tool, with its own advice. Deliberately not a blanket "use these sparingly":
    /// a single validate before answering costs seconds and saves a whole repair iteration, so
    /// discouraging it in general would suppress the one call that pays for itself.
    /// </summary>
    private static void Describe(StringBuilder builder, string tool, int maxCalls)
    {
        var budget = maxCalls.ToString(CultureInfo.InvariantCulture);
        var line = tool switch
        {
            ToolPolicy.Names.Validate =>
                $"- validate(files) — run this once before you answer, every time, passing every file you have written or changed. Fix what it reports, then answer. Limit {budget}.",
            ToolPolicy.Names.ResourceSchema =>
                $"- resource_schema(resourceType, attribute) — use it when you are unsure whether an argument exists at the pinned provider version, instead of guessing. Limit {budget}.",
            ToolPolicy.Names.ScanSecurity =>
                $"- scan_security(files) — use it once if you wrote or changed something security relevant, passing those files; with no files it scans the configuration as it stands. Prefer an attribute fix; do not add a resource type to silence a finding. Limit {budget}.",
            ToolPolicy.Names.ReadProjectFile =>
                $"- read_project_file(path) — use it when a file that was already here decides what you should write. Your own draft is in this message already. Limit {budget}.",
            ToolPolicy.Names.EstimateCost =>
                $"- estimate_cost() — use it once. Limit {budget}.",
            _ => $"- {tool} — limit {budget}.",
        };
        builder.AppendLine(line);
    }
}
