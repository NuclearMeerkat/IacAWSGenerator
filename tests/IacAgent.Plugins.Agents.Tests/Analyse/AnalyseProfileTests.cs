using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests.Analyse;

/// <summary>
/// The guarantee this profile exists for. Mistaking a change request for a question wastes a run;
/// mistaking a question for a change request modifies real infrastructure. A model's classification
/// is a hint, a missing agent is a guarantee, and the guarantee has to sit on the side where the
/// damage is — so these assertions are about what the profile cannot contain.
/// </summary>
public sealed class AnalyseProfileTests
{
    [Fact]
    public void Profile_HasNoDeveloper()
    {
        using var scope = AgentTestHost.Open(new ScriptedChatClient("ok"));

        var agents = scope.Profile("analyse").Agents;

        Assert.DoesNotContain(agents, agent => agent.Role == AgentRole.Developer);
    }

    /// <summary>
    /// Every other profile has exactly one developer, which is what makes this one's absence a
    /// deliberate property rather than an oversight.
    /// </summary>
    [Theory]
    [InlineData("solo")]
    [InlineData("trio")]
    [InlineData("full")]
    public void EveryWritingProfile_HasExactlyOneDeveloper(string name)
    {
        using var scope = AgentTestHost.Open(new ScriptedChatClient("ok"));

        var developers = scope.Profile(name).Agents.Count(agent => agent.Role == AgentRole.Developer);

        Assert.Equal(1, developers);
    }

    [Fact]
    public void Profile_AsksTheAdvisorsAndTheReviewer()
    {
        using var scope = AgentTestHost.Open(new ScriptedChatClient("ok"));

        var names = scope.Profile("analyse").Agents.Select(agent => agent.Name).ToList();

        Assert.Equal(["architect", "finops-explainer", "security-reviewer"], names);
    }

    /// <summary>
    /// An orchestrator would ask the user questions, and nothing it decided could be acted on here.
    /// Analysis reads what is there rather than gathering requirements for something new.
    /// </summary>
    [Fact]
    public void Profile_HasNoOrchestrator()
    {
        using var scope = AgentTestHost.Open(new ScriptedChatClient("ok"));

        Assert.DoesNotContain(scope.Profile("analyse").Agents, agent => agent.Role == AgentRole.Orchestrator);
    }
}
