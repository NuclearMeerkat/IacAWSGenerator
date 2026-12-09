using System.Text.Json;

using IacAgent.Host.Terraform;

namespace IacAgent.Host.Analyse;

/// <summary>A finding turned into something <c>generate</c> can act on.</summary>
/// <param name="Prompt">
/// The finding stated as a problem, never as a patch. The orchestrator plans it, the developer
/// implements it, the gates check it. Applying findings as patches would make this an autofix tool
/// whose output never passes through the pipeline.
/// </param>
/// <param name="Named">
/// Addresses the user has now authorised changing by choosing this finding. Selecting it is what
/// names them, which moves them out of "report only" and into "may be modified, destroy still asks".
/// </param>
public sealed record FixRequest(string Prompt, IReadOnlyList<string> Named);

/// <summary>
/// Reads <c>findings.json</c> and turns one entry into a request.
/// </summary>
/// <remarks>
/// Findings are derived state, so a stale one is refused rather than acted on. Ids are positional
/// within an analysis: if the Terraform has changed since, <c>F2</c> may now point at different
/// code, and silently renumbering would act on something the user never read.
/// </remarks>
public static class FixReader
{
    /// <summary>Loads the finding with <paramref name="id"/>, or explains why it cannot be used.</summary>
    public static FixResult Read(string directory, string id)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(id);
        var root = Path.GetFullPath(directory);
        var path = Path.Combine(root, ".iacagent", "context", "findings.json");
        if (!File.Exists(path))
        {
            return FixResult.Fail($"There is no analysis to fix from. Run: iacagent analyse --out {directory}");
        }

        FindingsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(File.ReadAllText(path), FindingsJson.TypeInfo);
        }
        catch (JsonException)
        {
            return FixResult.Fail("The recorded analysis could not be read. Run iacagent analyse again.");
        }
        catch (IOException exception)
        {
            return FixResult.Fail(exception.Message);
        }

        if (document is null)
        {
            return FixResult.Fail("The recorded analysis is empty. Run iacagent analyse again.");
        }

        var project = ConfigurationReader.Read(root);
        if (project is null)
        {
            return FixResult.Fail("There is no Terraform here to fix.");
        }

        if (!string.Equals(document.Hash, ConfigurationHash.Of(project.Directory, project.Files), StringComparison.Ordinal))
        {
            return FixResult.Fail(
                $"The Terraform has changed since that analysis, so {id} may now point at different code. Run iacagent analyse again.");
        }

        var finding = document.Findings.FirstOrDefault(candidate => string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
        if (finding is null)
        {
            var known = document.Findings.Count == 0 ? "none" : string.Join(", ", document.Findings.Take(10).Select(item => item.Id));
            return FixResult.Fail($"There is no finding {id} in the recorded analysis. It has: {known}.");
        }

        return FixResult.Ok(new FixRequest(Describe(finding), Addresses(root, finding.File)));
    }

    private static string Describe(FindingDocument finding)
    {
        var where = string.IsNullOrWhiteSpace(finding.File)
            ? "this configuration"
            : finding.File + (finding.Line is null ? string.Empty : ":" + finding.Line);
        return $"Resolve this finding in the existing configuration. {finding.Summary} "
            + $"It was reported by {finding.RuleId} at {where}. "
            + "Change the smallest thing that resolves it and leave everything else exactly as it is.";
    }

    /// <summary>
    /// Everything declared in the finding's file.
    /// </summary>
    /// <remarks>
    /// File granularity rather than the single resource the finding points at, and deliberately so:
    /// a finding's fix often touches a neighbour — an access block has to reference the bucket beside
    /// it — and the reader does not track line numbers, so the resource on a given line is not known.
    /// It grants more than the finding strictly needs, bounded by the rule that nothing which existed
    /// before may disappear.
    /// </remarks>
    private static IReadOnlyList<string> Addresses(string root, string file)
    {
        if (string.IsNullOrWhiteSpace(file))
        {
            return [];
        }

        try
        {
            var path = Path.Combine(root, Path.GetFileName(file));
            return File.Exists(path)
                ? HclReader.Read(File.ReadAllText(path)).Select(block => block.Type + "." + block.Name).ToList()
                : [];
        }
        catch (IOException)
        {
            return [];
        }
    }
}

/// <summary>Either a request to act on, or the reason there is not one.</summary>
public sealed record FixResult(FixRequest? Request, string? Problem)
{
    internal static FixResult Ok(FixRequest request)
    {
        return new FixResult(request, null);
    }

    internal static FixResult Fail(string problem)
    {
        return new FixResult(null, problem);
    }
}
