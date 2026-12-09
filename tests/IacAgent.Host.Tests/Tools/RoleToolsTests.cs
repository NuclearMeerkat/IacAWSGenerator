using IacAgent.Core;
using IacAgent.Host.Tools;

namespace IacAgent.Host.Tests.Tools;

public sealed class RoleToolsTests
{
    /// <summary>
    /// Only the developer gets check: its draft is the one thing no gate has judged yet. Reviewers run
    /// after the gates and are handed their findings, so a checker would only repeat them.
    /// </summary>
    [Fact]
    public void Granted_MatchesTheRoleMatrix()
    {
        Assert.Equal(
            [ToolPolicy.Names.Check, ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
            RoleTools.Granted(new NamedAgent("developer", AgentRole.Developer)));
        Assert.Equal(
            [ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
            RoleTools.Granted(new NamedAgent("security-reviewer", AgentRole.Reviewer)));
        Assert.Equal([ToolPolicy.Names.ReadProjectFile], RoleTools.Granted(new NamedAgent("finops-explainer", AgentRole.Reviewer)));
        Assert.Equal([ToolPolicy.Names.ReadProjectFile], RoleTools.Granted(new NamedAgent("orchestrator", AgentRole.Orchestrator)));
        Assert.Equal([ToolPolicy.Names.ReadProjectFile], RoleTools.Granted(new NamedAgent("architect", AgentRole.Advisor)));
    }

    private sealed class NamedAgent(string name, AgentRole role) : IAgent
    {
        public string Name => name;

        public AgentRole Role => role;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
