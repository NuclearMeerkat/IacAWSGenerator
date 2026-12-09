using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace IacAgent.Host.Analyse;

/// <summary>One thing worth fixing, with an id a later <c>generate --fix</c> can name.</summary>
/// <param name="Id">Stable within one analysis, as <c>F1</c>, <c>F2</c>. Short enough to type.</param>
/// <param name="Kind">Where it came from: <c>security</c>, <c>cost</c> or <c>validate</c>.</param>
/// <param name="Severity">As the checker reported it.</param>
/// <param name="File">The file it points at, when it points at one.</param>
/// <param name="Line">The line, when the checker gave one.</param>
/// <param name="RuleId">The checker's own identifier, so the finding can be looked up.</param>
/// <param name="Summary">
/// What is wrong, in the checker's words. Phrased as a problem rather than as a patch: a finding
/// reaches the orchestrator as a request, and the plan-implement-gate path is what decides the fix.
/// </param>
public sealed record FindingDocument(
    string Id,
    string Kind,
    string Severity,
    string File,
    int? Line,
    string RuleId,
    string Summary);

/// <summary>
/// An analysis of one configuration, stored at <c>.iacagent/context/findings.json</c>.
/// </summary>
/// <param name="Hash">
/// The fingerprint of the Terraform the findings were read from. Findings are derived state, so
/// <c>--fix</c> re-scans rather than trusting a week-old id that may now point at different code.
/// </param>
public sealed record FindingsDocument
{
    /// <summary>Gets the schema version.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets when the analysis ran.</summary>
    public string AnalysedAtUtc { get; init; } = string.Empty;

    /// <summary>Gets the fingerprint of the files the findings came from.</summary>
    public string Hash { get; init; } = string.Empty;

    /// <summary>Gets the findings, most severe first.</summary>
    public IReadOnlyList<FindingDocument> Findings { get; init; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(FindingsDocument))]
internal sealed partial class FindingsJsonContext : JsonSerializerContext;

/// <summary>How findings.json is written. Relaxed escaping, because people read this file.</summary>
internal static class FindingsJson
{
    public static JsonTypeInfo<FindingsDocument> TypeInfo { get; } = new FindingsJsonContext(
        new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).FindingsDocument;
}
