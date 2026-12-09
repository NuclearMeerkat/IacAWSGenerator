namespace IacAgent.Core;

/// <summary>What an agent decided during one invocation.</summary>
/// <param name="Assumptions">
/// Choices the agent made for itself. An agent that cannot decide something does not stop and wait:
/// it chooses, declares it here, and the orchestrator decides at the top of the next iteration
/// whether anything declared needs a person.
/// </param>
/// <param name="RequestsRevision">
/// Set by a reviewer asking for one more developer pass. A reviewer has this one lever and no other:
/// it can never accept a run, skip a gate, or downgrade a blocking finding.
/// </param>
/// <param name="Declined">
/// The request is not AWS infrastructure, and <c>FailureMessage</c> is the one sentence saying so.
/// Distinct from <c>Failed</c>: nothing went wrong, the tool was asked for something it does not do.
/// </param>
/// <param name="Briefs">
/// One task per agent, written by the orchestrator. Additive: each agent still sees the user's prompt.
/// </param>
public sealed record AgentResult(
    IReadOnlyList<string> Assumptions,
    string? RequirementsJson = null,
    IReadOnlyList<GeneratedFile>? Files = null,
    string? Review = null,
    TokenCount? Tokens = null,
    bool Failed = false,
    string? FailureMessage = null,
    bool NeedsHuman = false,
    bool RequestsRevision = false,
    IReadOnlyDictionary<string, string>? Briefs = null,
    bool Declined = false);
