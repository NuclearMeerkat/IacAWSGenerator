using IacAgent.Core;
using IacAgent.Host.Configuration;

namespace IacAgent.Host.Tools;

/// <summary>
/// The tool grant for one role. Static, and the same on every run: the orchestrator chooses the
/// question, not what the agent is able to do.
/// </summary>
internal static class RoleTools
{
    /// <summary>Builds the toolbox for this agent, or null when the run has tools off or the role has none.</summary>
    public static IAgentTools? Create(
        IAgent agent,
        GenerateRequest request,
        string workspace,
        IReadOnlyList<IGate> gates,
        IProcessRunner processRunner)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(request);
        var granted = Granted(agent);
        if (granted.Length == 0)
        {
            return null;
        }

        var policy = request.Tools.Only(granted);
        return policy.Enabled
            ? new AgentToolbox(gates, processRunner, workspace, request.Existing, policy)
            : null;
    }

    /// <summary>The tools this agent may call. The developer never receives Trivy or a cost estimate.</summary>
    public static string[] Granted(IAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        return agent.Name switch
        {
            "security-reviewer" =>
            [
                ToolPolicy.Names.ResourceSchema,
                ToolPolicy.Names.ScanSecurity,
                ToolPolicy.Names.ReadProjectFile,
            ],
            "finops-explainer" =>
            [
                ToolPolicy.Names.ReadProjectFile,
                ToolPolicy.Names.EstimateCost,
            ],
            _ => agent.Role switch
            {
                AgentRole.Orchestrator => [ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
                AgentRole.Advisor => [ToolPolicy.Names.ReadProjectFile],
                AgentRole.Developer =>
                [
                    ToolPolicy.Names.Validate,
                    ToolPolicy.Names.ResourceSchema,
                    ToolPolicy.Names.ScanSecurity,
                    ToolPolicy.Names.ReadProjectFile,
                ],
                _ => [],
            },
        };
    }
}
