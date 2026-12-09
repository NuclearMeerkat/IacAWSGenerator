namespace IacAgent.Core;

/// <summary>
/// Gate names: the three real gates, and the synthetic ones the host records when an agent stops the
/// run before a real gate could run.
/// </summary>
/// <remarks>
/// The real names were literals in five places — the repair loop, two score formulas, the plan
/// reviewer, and each gate's own <see cref="IGate.Name"/> — so renaming a gate meant five edits and
/// a silent mismatch if one was missed. They are here because the tools made it six.
/// </remarks>
public static class KnownGates
{
    /// <summary>Formats, initialises and validates the configuration. Order 10.</summary>
    public const string Validate = "validate";

    /// <summary>Checks the configuration against the Checkov policy. Order 20.</summary>
    public const string Checkov = "checkov";

    /// <summary>Prices the configuration against the budget. Order 30, and only with a budget.</summary>
    public const string Infracost = "infracost";

    /// <summary>The orchestrator stopped the run before any Terraform was written.</summary>
    public const string Orchestrator = "orchestrator";

    /// <summary>The developer returned nothing the real gates can check.</summary>
    public const string Developer = "developer";
}
