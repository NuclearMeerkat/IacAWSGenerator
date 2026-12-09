using System.Text.Json;

using IacAgent.Core;

namespace IacAgent.Host.Benchmark;

/// <summary>
/// Turns a Trivy report into advisory issues for the security reviewer. Nothing here blocks a run.
/// </summary>
/// <remarks>
/// The access-block family (AWS-0086, AWS-0087, AWS-0091, AWS-0093) is one missing
/// <c>aws_s3_bucket_public_access_block</c> reported four times. Those ids come from the 7 December
/// upload-inbox scan recorded in <c>docs/backlog.md</c>. They collapse to one advisory. The
/// customer-managed-key check AWS-0132 stays advisory too: baseline does not demand a new key.
/// The blocking list is empty on purpose, so showing Trivy to the reviewer does not put it in the
/// repair loop.
/// </remarks>
internal static class TrivyAdvisory
{
    private static readonly string[] AccessBlockFamily = ["AWS-0086", "AWS-0087", "AWS-0091", "AWS-0093"];

    public static IReadOnlyList<GateIssue> Read(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(Extract(output));
        }
        catch (JsonException)
        {
            return [];
        }

        using (document)
        {
            return Read(document.RootElement);
        }
    }

    private static List<GateIssue> Read(JsonElement root)
    {
        var issues = new List<GateIssue>();
        var collapsed = new HashSet<string>(StringComparer.Ordinal);
        if (!root.TryGetProperty("Results", out var results) || results.ValueKind != JsonValueKind.Array)
        {
            return issues;
        }

        foreach (var result in results.EnumerateArray())
        {
            if (!result.TryGetProperty("Misconfigurations", out var findings) || findings.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var finding in findings.EnumerateArray())
            {
                Add(issues, collapsed, finding);
            }
        }

        return issues;
    }

    private static void Add(List<GateIssue> issues, HashSet<string> collapsed, JsonElement finding)
    {
        var status = Text(finding, "Status");
        if (string.Equals(status, "PASS", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var id = Text(finding, "ID") ?? string.Empty;
        var resource = string.Empty;
        int? line = null;
        if (finding.TryGetProperty("CauseMetadata", out var cause))
        {
            resource = Text(cause, "Resource") ?? string.Empty;
            if (cause.TryGetProperty("StartLine", out var start) && start.TryGetInt32(out var parsed))
            {
                line = parsed;
            }
        }

        if (AccessBlockFamily.Contains(id, StringComparer.Ordinal))
        {
            if (!collapsed.Add(resource))
            {
                return;
            }

            issues.Add(new GateIssue(
                resource,
                line,
                "AWS-0086",
                "HIGH",
                "One public-access block is missing. AWS-0086, AWS-0087, AWS-0091 and AWS-0093 are that one gap. Add aws_s3_bucket_public_access_block for this bucket. This is advisory.",
                IsBlocking: false));
            return;
        }

        var title = Text(finding, "Title") ?? id;
        issues.Add(new GateIssue(resource, line, id.Length == 0 ? "trivy" : id, Text(finding, "Severity") ?? "UNKNOWN", title, IsBlocking: false));
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static string Extract(string output)
    {
        var start = output.IndexOf('{');
        var end = output.LastIndexOf('}');
        return start >= 0 && end > start ? output[start..(end + 1)] : output;
    }
}
