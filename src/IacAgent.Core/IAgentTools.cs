namespace IacAgent.Core;

/// <summary>
/// What one tool call returned, and whether it did any work.
/// </summary>
/// <param name="Text">What the agent is told. Always a sentence it can act on, never an exception.</param>
/// <param name="Ran">
/// False when the call was refused for being over budget, or answered from the previous identical
/// call. Accounting needs the difference; the agent does not.
/// </param>
public sealed record ToolResult(string Text, bool Ran)
{
    /// <summary>A refusal. Phrased as an instruction, because a model that is told to stop stops.</summary>
    public static ToolResult Refused(string reason)
    {
        return new ToolResult(reason, Ran: false);
    }
}

/// <summary>
/// The checkers, offered to an agent as questions it can ask while drafting. The same binaries the
/// gates run, at a different point and with no authority: a tool answers, it never accepts.
/// </summary>
/// <remarks>
/// Infrastructure, like <see cref="IUserInteraction"/> and <see cref="IProcessRunner"/>, not a
/// profile extension point. The host implements it, binds it to one workspace and one iteration, and
/// hands it to an agent through <see cref="AgentContext"/>. No method takes a path from the model:
/// the implementation already knows the directory, so an agent still never reaches the filesystem
/// itself and cannot point a checker at something that is not its own work.
/// </remarks>
public interface IAgentTools
{
    /// <summary>Gets how many times each tool has actually run this iteration.</summary>
    IReadOnlyDictionary<string, int> Calls { get; }

    /// <summary>Gets the total wall-clock milliseconds spent in tools this iteration.</summary>
    long ElapsedMs { get; }

    /// <summary>Gets every call made this iteration, in order, with what was passed and answered.</summary>
    IReadOnlyList<ToolCallRecord> Log { get; }

    /// <summary>Gets the names of the tools this agent may call.</summary>
    IReadOnlyList<string> Available { get; }

    /// <summary>
    /// Gets the budget being enforced, so the instructions an agent is given can be rendered from the
    /// same numbers the host applies. A prompt that states a limit of its own drifts from the limit
    /// in force, which is the defect <see cref="KnownGates"/> exists to prevent elsewhere.
    /// </summary>
    ToolPolicy Policy { get; }

    /// <summary>
    /// Runs every gate on <paramref name="draft"/> laid over the configuration as it stands, the way
    /// the host will merge the agent's answer, and reports what would block it. The same gates, in the
    /// same order, so the answer is the verdict the gates are about to give. The draft is passed in
    /// because it exists only in the agent's reply until the agent answers.
    /// </summary>
    /// <param name="draft">The files written or changed this turn. Empty checks the configuration as it stands.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task<ToolResult> CheckAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken);

    /// <summary>Reports whether <paramref name="resourceType"/> supports <paramref name="attribute"/>.</summary>
    Task<ToolResult> ResourceSchemaAsync(string resourceType, string? attribute, CancellationToken cancellationToken);

    /// <summary>Reads one file that existed before the run started.</summary>
    Task<ToolResult> ReadProjectFileAsync(string relativePath, CancellationToken cancellationToken);
}
