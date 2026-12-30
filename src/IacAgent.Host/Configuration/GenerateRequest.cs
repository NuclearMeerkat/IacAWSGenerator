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
    string Temperature = RunSettings.DefaultTemperature)
{
    /// <summary>Gets the tool budget for this run. Off unless asked for.</summary>
    public ToolPolicy Tools { get; init; } = ToolPolicy.Off;

    /// <summary>
    /// Gets a value indicating whether the checkers run for the record only, with the first artifact
    /// accepted whatever they say.
    /// </summary>
    /// <remarks>
    /// The baseline arm of the comparison: one shot, no repair, no acceptance test. It does not
    /// weaken the rule that the gates decide, because nothing else decides either -- no agent
    /// approves its own work here, the run simply emits what it produced on the operator's
    /// instruction. Every checker still runs and is still recorded, so the arm stays scoreable
    /// against the others.
    /// </remarks>
    public bool Ungated { get; init; }

    /// <summary>Gets what the directory held before the run.</summary>
    public ExistingConfiguration Existing { get; init; } = ExistingConfiguration.None;

    /// <summary>
    /// Addresses the user authorised changing by some means other than naming them in the prompt —
    /// today, by choosing a finding with <c>--fix</c>. Merged with whatever the prompt names.
    /// </summary>
    public IReadOnlyList<string> NamedAddresses { get; init; } = [];

    /// <summary>
    /// Gets whether the security reviewer is shown Trivy findings. Off by default, so the held-out
    /// scanner stays held out unless a suite arm opts in with <c>checkov+trivy</c>.
    /// </summary>
    public bool RevealTrivy { get; init; }
}
