using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests.Full;

public sealed class FinOpsExplainerAgentTests
{
    [Fact]
    public async Task RunAsync_ReturnsCostNotesFromTheCheapModel()
    {
        var client = new ScriptedChatClient("The Lambda is the only priced resource.");
        using var scope = AgentTestHost.Open(client);
        var finops = scope.Profile("full").Agents.Single(agent => agent.Name == "finops-explainer");

        var result = await finops.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.Equal("The Lambda is the only priced resource.", result.Review);
        Assert.Equal(ModelTier.Cheap, scope.Router.LastTier);
        Assert.Equal(AgentRole.Reviewer, finops.Role);
        Assert.False(result.RequestsRevision);
    }

    /// <summary>It reviews written Terraform. Before, it was sent only the task and reviewed blind.</summary>
    [Fact]
    public async Task RunAsync_AfterTheGates_SeesTheConfigurationAndTheCostCheck()
    {
        var client = new ScriptedChatClient("ok");
        using var scope = AgentTestHost.Open(client);
        var finops = scope.Profile("full").Agents.Single(agent => agent.Name == "finops-explainer");
        var cost = new GateResult(KnownGates.Infracost, false, [new GateIssue(string.Empty, null, KnownGateRules.BudgetExceeded, "HIGH", "$42 a month is above the $10 budget.")]);
        var context = new AgentContext("hello", true, """{"summary":"api"}""", new Artifact(".", [new GeneratedFile("main.tf", "resource \"aws_nat_gateway\" \"n\" {}")]), [cost]);

        await finops.RunAsync(context, CancellationToken.None);

        Assert.Contains("Configuration:", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("aws_nat_gateway", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("$42 a month", client.LastUser, StringComparison.Ordinal);
    }

    /// <summary>The architect runs before any Terraform exists. Its message must not change.</summary>
    [Fact]
    public async Task RunAsync_Architect_GetsNoConfigurationSection()
    {
        var client = new ScriptedChatClient("ok");
        using var scope = AgentTestHost.Open(client);
        var architect = scope.Profile("full").Agents.Single(agent => agent.Name == "architect");

        await architect.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.DoesNotContain("Configuration:", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_RevisePrefix_AsksForOneRevision()
    {
        var client = new ScriptedChatClient("REVISE: drop the second queue.");
        using var scope = AgentTestHost.Open(client);
        var finops = scope.Profile("full").Agents.Single(agent => agent.Name == "finops-explainer");

        var result = await finops.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.True(result.RequestsRevision);
    }
}
