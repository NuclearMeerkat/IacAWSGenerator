using System.Globalization;

using IacAgent.Core;
using IacAgent.Host.Findings;

namespace IacAgent.Host.Analyse;

/// <summary>Turns gate issues into findings a person can refer to by name.</summary>
internal static class FindingList
{
    private static readonly string[] Order = ["CRITICAL", "HIGH", "MEDIUM", "LOW", "UNKNOWN"];

    /// <summary>
    /// Numbers the issues, most severe first, so the ids a person sees are stable within one analysis
    /// and the ones worth reading come first.
    /// </summary>
    /// <remarks>
    /// Ordering is by severity, then by file and line, so two analyses of unchanged files produce
    /// the same ids. The hash recorded alongside is what catches the case where they should not.
    /// </remarks>
    public static IReadOnlyList<FindingDocument> From(IReadOnlyList<GateResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var ranked = results
            .SelectMany(result => result.Issues.Select(issue => (result.GateName, Issue: issue, Severity: Grade(result.GateName, issue))))
            .OrderBy(pair => Rank(pair.Severity))
            .ThenBy(pair => pair.Issue.File, StringComparer.OrdinalIgnoreCase)
            .ThenBy(pair => pair.Issue.Line ?? 0)
            .ThenBy(pair => pair.Issue.RuleId, StringComparer.Ordinal)
            .ToList();

        var findings = new List<FindingDocument>(ranked.Count);
        for (var index = 0; index < ranked.Count; index++)
        {
            var (gate, issue, severity) = ranked[index];
            findings.Add(new FindingDocument(
                "F" + (index + 1).ToString(CultureInfo.InvariantCulture),
                Kind(gate),
                severity,
                issue.File,
                issue.Line,
                issue.RuleId,
                issue.Message));
        }

        return findings;
    }

    /// <summary>
    /// The grade to show. Checkov's free tier leaves severity empty, so every finding would read
    /// UNKNOWN and a list of eight would be unorderable — the one asking for a public access block
    /// indistinguishable from the one asking for cross-region replication. The published grade table
    /// is what separates them, and it is the same table the benchmark scores against.
    /// </summary>
    private static string Grade(string gateName, GateIssue issue)
    {
        if (!string.IsNullOrWhiteSpace(issue.Severity) && !string.Equals(issue.Severity, "UNKNOWN", StringComparison.OrdinalIgnoreCase))
        {
            return issue.Severity.ToUpperInvariant();
        }

        return gateName == KnownGates.Checkov
            ? CheckovSeverityCatalog.Grade(issue.RuleId).ToString().ToUpperInvariant()
            : "UNKNOWN";
    }

    private static string Kind(string gateName)
    {
        return gateName switch
        {
            KnownGates.Checkov => "security",
            KnownGates.Infracost => "cost",
            _ => "validate",
        };
    }

    private static int Rank(string severity)
    {
        var at = Array.FindIndex(Order, known => string.Equals(known, severity, StringComparison.OrdinalIgnoreCase));
        return at < 0 ? Order.Length : at;
    }
}
