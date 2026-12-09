namespace IacAgent.Host.Configuration;

/// <summary>Values supplied by one configuration layer. Null means the layer did not set the value.</summary>
public sealed record SettingsOverlay
{
    /// <summary>Gets the profile name.</summary>
    public string? Profile { get; init; }

    /// <summary>Gets the output directory.</summary>
    public string? OutputDirectory { get; init; }

    /// <summary>Gets the strong-tier model id.</summary>
    public string? ModelStrong { get; init; }

    /// <summary>Gets the cheap-tier model id.</summary>
    public string? ModelCheap { get; init; }

    /// <summary>Gets the local model endpoint. When set, the run does not use OpenRouter.</summary>
    public string? Endpoint { get; init; }

    /// <summary>Gets the repair limit.</summary>
    public int? MaxRepairIterations { get; init; }

    /// <summary>Gets the token limit for the whole run.</summary>
    public int? MaxTotalTokens { get; init; }

    /// <summary>Gets the Checkov policy name.</summary>
    public string? Security { get; init; }

    /// <summary>Gets the raw temperature text.</summary>
    public string? Temperature { get; init; }

    /// <summary>Gets whether interactive questions are skipped.</summary>
    public bool? AutoApprove { get; init; }

    /// <summary>Gets whether debug logging is enabled.</summary>
    public bool? Verbose { get; init; }

    /// <summary>Gets the raw monthly budget text, in USD.</summary>
    public string? Budget { get; init; }

    /// <summary>Gets whether agents may run the checkers themselves while drafting.</summary>
    public bool? Tools { get; init; }

    /// <summary>Gets whether the checkers run for the record only, with the first result kept.</summary>
    public bool? Ungated { get; init; }
}
