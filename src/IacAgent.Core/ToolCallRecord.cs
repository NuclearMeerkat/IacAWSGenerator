namespace IacAgent.Core;

/// <summary>One tool call as the agent made it and as it was answered.</summary>
/// <param name="Tool">The tool's name, from <see cref="ToolPolicy.Names"/>.</param>
/// <param name="Input">What the agent passed, summarised: file names and sizes, never file content.</param>
/// <param name="Answer">The start of the answer the agent was given.</param>
/// <param name="Ran">False when the call was refused or answered from an identical earlier call.</param>
/// <remarks>
/// Recorded because counts alone could not explain the pilot: a developer called its checker twice
/// and still answered without files, and nothing written down said what it had passed or been told.
/// </remarks>
public sealed record ToolCallRecord(string Tool, string Input, string Answer, bool Ran);
