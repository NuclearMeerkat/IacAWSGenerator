namespace IacAgent.Host.Configuration;

/// <summary>The settings for one invocation after command flags, environment variables, and iacagent.json are combined.</summary>
public sealed record RunSettings
{
    /// <summary>Gets the profile name.</summary>
    public required string Profile { get; init; }

    /// <summary>Gets the output directory.</summary>
    public required string OutputDirectory { get; init; }

    /// <summary>Gets the strong-tier model id.</summary>
    public string? ModelStrong { get; init; }

    /// <summary>Gets the cheap-tier model id.</summary>
    public string? ModelCheap { get; init; }

    /// <summary>Gets the local model endpoint. Empty means OpenRouter.</summary>
    public string? Endpoint { get; init; }

    /// <summary>Gets the repair limit. Null means the profile value is used.</summary>
    public int? MaxRepairIterations { get; init; }

    /// <summary>Gets the token limit. Null means the profile value is used.</summary>
    public int? MaxTotalTokens { get; init; }

    /// <summary>Gets the Checkov policy. <c>baseline</c> or <c>strict</c>.</summary>
    public string Security { get; init; } = "baseline";

    /// <summary>Gets the CLI informational version recorded in run.json.</summary>
    public string ToolVersion { get; init; } = "";

    /// <summary>Gets the temperature text: a number from 0 to 2, or <c>none</c>.</summary>
    public string Temperature { get; init; } = "0.2";

    /// <summary>Gets whether interactive questions are skipped.</summary>
    public bool AutoApprove { get; init; }

    /// <summary>Gets whether debug logging is enabled.</summary>
    public bool Verbose { get; init; }

    /// <summary>Gets the winning budget text before it is parsed.</summary>
    public string? BudgetText { get; init; }

    /// <summary>Gets the monthly budget in USD. Null means no budget gate.</summary>
    public decimal? MonthlyBudgetUsd { get; init; }

    /// <summary>
    /// Gets whether agents may run the checkers themselves while drafting. Off by default, and off is
    /// the control arm: no toolbox is created, so nothing is attached to a model request and nothing
    /// is said about tools in any prompt.
    /// </summary>
    public bool Tools { get; init; }

    /// <summary>
    /// Gets whether the checkers run for the record only and the first result is kept. The baseline
    /// arm of the comparison, and a legitimate way to ask for Terraform you intend to check yourself.
    /// </summary>
    public bool Ungated { get; init; }
}
