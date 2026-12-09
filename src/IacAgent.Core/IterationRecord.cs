namespace IacAgent.Core;

/// <summary>One pass of agents and gates.</summary>
/// <param name="ToolCalls">
/// How many times each tool actually ran, by name. Empty when tools were off.
/// </param>
/// <param name="ToolMs">Wall-clock milliseconds spent running tools.</param>
/// <remarks>
/// The tool counts are recorded because tool support varies by model and provider, and a model that
/// quietly ignores the tools it was offered is indistinguishable from a worse architecture unless
/// the difference is written down. Without this the whole tools-on/off comparison could report "no
/// effect" when the real answer was "never attempted".
/// </remarks>
public sealed record IterationRecord(
    int Index,
    IReadOnlyList<GateSummary> Gates,
    TokenCount Tokens,
    IReadOnlyDictionary<string, int>? ToolCalls = null,
    long ToolMs = 0);
