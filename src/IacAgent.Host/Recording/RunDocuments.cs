using System.Text.Json.Serialization;

namespace IacAgent.Host.Recording;

internal sealed class RunTokensDocument
{
    public int Input { get; init; }

    public int Output { get; init; }

    public long DecodeMs { get; init; }
}

internal sealed class RunGateDocument
{
    public required string Name { get; init; }

    public bool Passed { get; init; }

    public int IssueCount { get; init; }

    public int BlockingCount { get; init; }

    public long DurationMs { get; init; }
}

internal sealed class RunIterationDocument
{
    public int Index { get; init; }

    public required IReadOnlyList<RunGateDocument> Gates { get; init; }

    public required RunTokensDocument Tokens { get; init; }

    public int BlockingIssues { get; init; }

    public int AdvisoryIssues { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? CostUsd { get; init; }

    /// <summary>
    /// How many times each tool ran. Absent when tools were off, so a run with no entry and a run
    /// where the model ignored every tool it was offered cannot be confused.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, int>? ToolCalls { get; init; }

    /// <summary>
    /// Wall-clock milliseconds spent in tools. Counts towards local tool time, not decode time.
    /// Omitted when zero, so a run with tools off records exactly what it recorded before they
    /// existed — the control arm has to be unchanged to be a control.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long ToolMs { get; init; }

    /// <summary>Each tool call in order. Absent when tools were off or none was called.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RunToolCallDocument>? ToolLog { get; init; }

    /// <summary>Why the developer's answer could not be used, with the start of its reply. Absent when it could.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeveloperFailure { get; init; }

    /// <summary>
    /// The blocking issues this attempt left. Absent when there were none. Counts alone could not
    /// say whether a failed attempt was a missing archive, a wrong argument, or an open port.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RunIssueDocument>? Blocking { get; init; }
}

internal sealed class RunIssueDocument
{
    public required string Gate { get; init; }

    public required string File { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Line { get; init; }

    public required string Rule { get; init; }

    public required string Message { get; init; }
}

internal sealed class RunToolCallDocument
{
    public required string Tool { get; init; }

    public required string Input { get; init; }

    public required string Answer { get; init; }

    public bool Ran { get; init; }
}

internal sealed class RunModelsDocument
{
    public required string Strong { get; init; }

    public required string Cheap { get; init; }

    public required string Provider { get; init; }

    public required string Temperature { get; init; }

    /// <summary>Whether tool calls are known to work on the strong model. <c>confirmed</c> or <c>unconfirmed</c>.</summary>
    public string? FunctionCalling { get; init; }
}

internal sealed class RunToolsDocument
{
    public required string Terraform { get; init; }

    public required string Checkov { get; init; }
}

internal sealed class RunResourcesDocument
{
    public int Count { get; init; }

    public required IReadOnlyDictionary<string, int> Types { get; init; }
}

/// <summary>
/// What the run found that was already in the directory, and what it deliberately left alone.
/// </summary>
/// <remarks>
/// Recorded because a brownfield run can pass the gates while blocking findings remain in files it
/// did not write. That is the correct outcome — the run is accountable for what it wrote — but
/// "Gates passed" would otherwise read as "the project is clean" when only the new part is.
/// </remarks>
internal sealed class RunExistingDocument
{
    public int Files { get; init; }

    public int Resources { get; init; }

    public int Named { get; init; }

    /// <summary>Blocking findings reclassified as advisory because they are not this run's to fix.</summary>
    public int NotOurs { get; init; }
}

internal sealed class RunDocument
{
    public int SchemaVersion { get; init; }

    public required string RunId { get; init; }

    public required string StartedAtUtc { get; init; }

    public long DurationMs { get; init; }

    public required string Profile { get; init; }

    public required string Prompt { get; init; }

    public required string Security { get; init; }

    public required string ToolVersion { get; init; }

    public required RunToolsDocument Tools { get; init; }

    public required RunModelsDocument Models { get; init; }

    public required RunTokensDocument Tokens { get; init; }

    public required IReadOnlyList<RunIterationDocument> Iterations { get; init; }

    public required IReadOnlyList<string> Files { get; init; }

    public required RunResourcesDocument Resources { get; init; }

    public required IReadOnlyList<string> Assumptions { get; init; }

    public required string Outcome { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? CostUsd { get; init; }

    /// <summary>Absent on a run that started from an empty directory.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RunExistingDocument? Existing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get; init; }
}
