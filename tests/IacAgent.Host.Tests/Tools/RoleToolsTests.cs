using IacAgent.Core;
using IacAgent.Host.Tools;

namespace IacAgent.Host.Tests.Tools;

public sealed class RoleToolsTests
{
    [Fact]
    public void Granted_MatchesTheRoleMatrix()
    {
        Assert.Equal(
            [ToolPolicy.Names.ResourceSchema, ToolPolicy.Names.ReadProjectFile],
            RoleTools.Granted(new NamedAgent("orchestrator", AgentRole.Orchestrator)));
        Assert.Equal(
            [ToolPolicy.Names.ReadProjectFile],
            RoleTools.Granted(new NamedAgent("architect", AgentRole.Advisor)));
        Assert.DoesNotContain(
            ToolPolicy.Names.EstimateCost,
            RoleTools.Granted(new NamedAgent("developer", AgentRole.Developer)));
        Assert.Contains(
            ToolPolicy.Names.ScanSecurity,
            RoleTools.Granted(new NamedAgent("security-reviewer", AgentRole.Reviewer)));
        Assert.Contains(
            ToolPolicy.Names.EstimateCost,
            RoleTools.Granted(new NamedAgent("finops-explainer", AgentRole.Reviewer)));
        Assert.DoesNotContain(
            ToolPolicy.Names.EstimateCost,
            RoleTools.Granted(new NamedAgent("security-reviewer", AgentRole.Reviewer)));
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
