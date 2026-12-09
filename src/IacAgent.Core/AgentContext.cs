namespace IacAgent.Core;

/// <summary>
/// Everything one agent is given for one invocation. The host fills it; an agent never reaches for
/// anything itself, which is what keeps every byte sent to a model inside the redaction rules.
/// </summary>
/// <param name="Prompt">The user's own words. Always present, for every agent.</param>
/// <param name="AutoApprove">True when nothing this run records can reach a person.</param>
/// <param name="RequirementsJson">The orchestrator's reading of the prompt. Adds to it, never replaces it.</param>
/// <param name="Artifact">The configuration as it currently stands.</param>
/// <param name="GateResults">What the gates said last time they ran.</param>
/// <param name="OtherFiles">Resource names in files this call is not being asked to change.</param>
/// <param name="DesignNotes">Advice from the advisors. Advice adds no resources the requirements omit.</param>
/// <param name="Brief">This agent's task, written by the orchestrator.</param>
/// <param name="Existing">What the directory held before the run. See <see cref="ExistingConfiguration"/>.</param>
/// <param name="Assumptions">Every choice declared so far this run, by any agent.</param>
/// <param name="Cost">Monthly cost at the declared load, for the agent that explains cost.</param>
/// <param name="Advisory">Findings that do not block, for the agent that reviews them.</param>
/// <param name="Tools">
/// The checkers this agent may run while drafting, bound by the host to one workspace and one
/// iteration. Null when tools are off, which is what makes that arm a true control: nothing is
/// attached to the request and nothing is said about tools in the prompt.
/// </param>
public sealed record AgentContext(
    string Prompt,
    bool AutoApprove,
    string? RequirementsJson = null,
    Artifact? Artifact = null,
    IReadOnlyList<GateResult>? GateResults = null,
    IReadOnlyList<string>? OtherFiles = null,
    string? DesignNotes = null,
    string? Brief = null,
    ExistingConfiguration? Existing = null,
    IReadOnlyList<string>? Assumptions = null,
    CostBreakdown? Cost = null,
    IReadOnlyList<GateIssue>? Advisory = null,
    IAgentTools? Tools = null);
