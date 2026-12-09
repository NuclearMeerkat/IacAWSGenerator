using IacAgent.Core;
using IacAgent.Host.Benchmark;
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
        IProcessRunner processRunner,
        UsageLoad load)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(request);
        // read_project_file reads only files that existed before the run. With none, every call
        // answers "no such file": in the pilot a developer spent its calls on its own main.tf that way.
        var granted = Granted(agent)
            .Where(tool => tool != ToolPolicy.Names.ReadProjectFile || request.Existing.Files.Count > 0)
            .ToArray();
        if (granted.Length == 0)
        {
            return null;
        }

        var policy = request.Tools.Only(granted);
        return policy.Enabled
            ? new AgentToolbox(gates, processRunner, workspace, request.Existing, policy, load)
            : null;
    }

    /// <summary>
    /// The tools this agent may call. Only the developer gets <c>check</c>: its draft is the one thing
    /// no gate has judged yet. Reviewers run after the gates and are handed their findings, so a
    /// checker would only repeat them. Reading a project file is offered to everyone, and only when
    /// the project had files before the run.
    /// </summary>
    public static string[] Granted(IAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        return agent.Name switch
        {
            "security-reviewer" => [ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
            _ => agent.Role switch
            {
                AgentRole.Developer => [ToolPolicy.Names.Check, ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
                _ => [ToolPolicy.Names.ReadProjectFile],
            },
        };
    }
}
