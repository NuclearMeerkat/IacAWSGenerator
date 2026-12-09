using IacAgent.Core;

namespace IacAgent.Host.Configuration;

/// <summary>One generate invocation passed to the pipeline.</summary>
/// <param name="Tools">
/// What the agents may run while drafting. <see cref="ToolPolicy.Off"/> is the default and is the
/// control arm: no toolbox is created, so nothing is attached to a request and nothing is said about
/// tools in any prompt.
/// </param>
/// <param name="Existing">
/// What the target directory held before this run. Frozen once, never refreshed, so a file the run
/// writes stays owned by it for every later iteration.
/// </param>
public sealed record GenerateRequest(
    string Prompt,
    string Profile,
    string OutputDirectory,
    string? ModelStrong,
    string? ModelCheap,
    string? Endpoint,
    int? MaxRepairIterations,
    int? MaxTotalTokens,
    bool AutoApprove,
    bool Verbose = false,
    string Security = "baseline",
    string ToolVersion = "",
    string Temperature = "0.2")
{
    /// <summary>Gets the tool budget for this run. Off unless asked for.</summary>
    public ToolPolicy Tools { get; init; } = ToolPolicy.Off;

    /// <summary>Gets what the directory held before the run.</summary>
    public ExistingConfiguration Existing { get; init; } = ExistingConfiguration.None;

    /// <summary>
    /// Addresses the user authorised changing by some means other than naming them in the prompt —
    /// today, by choosing a finding with <c>--fix</c>. Merged with whatever the prompt names.
    /// </summary>
    public IReadOnlyList<string> NamedAddresses { get; init; } = [];
}
