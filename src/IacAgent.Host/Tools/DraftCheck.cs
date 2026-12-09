using System.Text;

using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Terraform;

using Microsoft.Extensions.Logging.Abstractions;

namespace IacAgent.Host.Tools;

/// <summary>
/// Gives a draft the verdict the gates are about to give it, before the agent submits.
/// </summary>
/// <remarks>
/// <para>
/// The draft is laid over a scratch copy of the workspace exactly as the host merges an answer, with
/// the same usage load, and the same <see cref="GateRunner"/> runs the same gates in the same order.
/// Findings in files the run may not touch are set aside the same way. A tool and a gate that could
/// disagree would be worse than no tool: an agent would submit work a checker had just called clean.
/// </para>
/// <para>
/// Only blocking issues are reported, because those are all a repair would send. Advisory findings
/// shown to a developer read as a list of things to add, which is how a design grows resources
/// nobody asked for.
/// </para>
/// </remarks>
internal sealed class DraftCheck(IReadOnlyList<IGate> gates, string workspace, ExistingConfiguration existing, UsageLoad load)
{
    /// <summary>Checks <paramref name="draft"/> and describes the verdict in words the agent can act on.</summary>
    public async Task<string> RunAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken)
    {
        var scratch = Directory.CreateTempSubdirectory("iacagent-draft-").FullName;
        try
        {
            if (Directory.Exists(workspace))
            {
                ConfigurationCopy.Copy(workspace, scratch);
            }

            try
            {
                WorkspaceFiles.Write(scratch, draft);
            }
            catch (InvalidOperationException exception)
            {
                return exception.Message + " Use a path relative to the project, such as main.tf.";
            }

            InfracostUsage.TryWrite(scratch, load);
            var passes = await new GateRunner(gates, NullLogger.Instance).RunAsync(new Artifact(scratch, draft), cancellationToken).ConfigureAwait(false);
            var scoped = OwnershipGuard.Rescope(passes.Select(pass => pass.Result).ToList(), existing);
            return Describe(scoped.Results.SelectMany(result => result.Issues).Where(issue => issue.IsBlocking).ToList());
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    private static string Describe(IReadOnlyList<GateIssue> blocking)
    {
        if (blocking.Count == 0)
        {
            return "Every gate passes this draft. Nothing has been submitted yet: answer with the files JSON.";
        }

        var text = new StringBuilder("These would fail the gates. Fix them, then answer with the files JSON:");
        foreach (var issue in blocking)
        {
            text.AppendLine();
            text.Append("- ");
            if (!string.IsNullOrEmpty(issue.File))
            {
                text.Append(issue.File).Append(issue.Line is null ? string.Empty : ":" + issue.Line).Append(' ');
            }

            text.Append('[').Append(issue.RuleId).Append("] ").Append(issue.Message);
        }

        return text.ToString();
    }
}
