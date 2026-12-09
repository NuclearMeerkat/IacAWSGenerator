using System.Text.Json.Serialization;

using IacAgent.Core;

namespace IacAgent.Host.Analyse;

/// <summary>What the configuration is, before anything is said about it.</summary>
public sealed record AnalyseSubject(
    int FileCount,
    int ResourceCount,
    IReadOnlyDictionary<string, int> ResourceTypes,
    int ModuleCount,
    string? AwsProviderVersion,
    string? Backend);

/// <summary>One agent's reading of the configuration.</summary>
public sealed record AnalyseNote(string Agent, string Text);

/// <summary>
/// The result of an analysis. It carries findings and opinions and no artifact, because nothing was
/// written.
/// </summary>
/// <param name="Unavailable">
/// Why there is no commentary, when there is none. The checkers run without a model, so an analysis
/// with findings and no opinions is a usable result rather than a failure.
/// </param>
public sealed record AnalyseReport(
    string Directory,
    AnalyseSubject? Subject,
    IReadOnlyList<FindingDocument> Findings,
    IReadOnlyList<AnalyseNote> Notes,
    TokenCount Tokens,
    string? Unavailable = null)
{
    /// <summary>A directory with no Terraform in it. Nothing to analyse is not a failure.</summary>
    public static AnalyseReport Empty(string directory)
    {
        return new AnalyseReport(directory, null, [], [], new TokenCount(0, 0));
    }
}

/// <summary>The configuration as the advisory agents are shown it.</summary>
internal sealed record InventoryDocument(
    string Summary,
    string Region,
    IReadOnlyList<string> Resources,
    IReadOnlyList<string> DataSources,
    IReadOnlyList<string> Variables,
    IReadOnlyList<string> Outputs,
    string? AwsProviderVersion,
    string? Backend);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(InventoryDocument))]
internal sealed partial class AnalyseJsonContext : JsonSerializerContext;
