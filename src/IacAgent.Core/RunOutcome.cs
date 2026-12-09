namespace IacAgent.Core;

/// <summary>How a generate run ended.</summary>
public enum RunOutcome
{
    Succeeded,

    /// <summary>
    /// The configuration was produced and no acceptance test was applied, because the run was asked
    /// not to apply one. Distinct from <see cref="Succeeded"/> on purpose: the checkers still ran and
    /// are still recorded, and they may well have failed. A run that was never judged must not report
    /// that it passed.
    /// </summary>
    Emitted,

    /// <summary>
    /// The request was not AWS infrastructure and the tool said so in one sentence. Not a gate failure:
    /// no gate ran, and counting it as one would put "out of scope" on the same scale as "broken".
    /// </summary>
    Declined,
    GateFailed,
    BudgetExceeded,
    NeedsHuman,
    ConfigError,
    Error,
    Cancelled,
}
