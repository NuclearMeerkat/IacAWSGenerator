using IacAgent.Core;

namespace IacAgent.Host.Pipeline;

/// <summary>The outcome of one pipeline run.</summary>
/// <param name="Message">What to tell the user when the outcome is not self-explanatory, such as a decline.</param>
public sealed record PipelineResult(RunOutcome Outcome, string OutputDirectory, string? Message = null);
