using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests;

/// <summary>
/// A model call is two messages, system and user, with no history. A format retry that sends only
/// "the previous reply was not JSON" gives the model no task at all, and a well-formed reply to that
/// — placeholder files, invented requirements — would be accepted as the answer. The retry has to
/// carry the original request. It must not carry the bad reply, which on a long output is the
/// expensive part (backlog C4).
/// </summary>
public sealed class FormatRetryTests
{
    private const string Prompt = "an inbox that accepts uploads at POST /uploads";
    private const string BadReply = "Sure! Here is your Terraform: resource aws_s3_bucket uploads";

    [Fact]
    public async Task Developer_FormatRetry_CarriesTheRequestNotTheBadReply()
    {
        var client = new ScriptedChatClient(BadReply, """{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext(Prompt, true, """{"summary":"upload inbox"}"""), CancellationToken.None);

        Assert.Equal(2, client.Users.Count);
        Assert.Contains(Prompt, client.Users[1], StringComparison.Ordinal);
        Assert.Contains("upload inbox", client.Users[1], StringComparison.Ordinal);
        Assert.DoesNotContain(BadReply, client.Users[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Orchestrator_FormatRetry_CarriesTheRequestNotTheBadReply()
    {
        var client = new ScriptedChatClient(BadReply, """{"assumptions":[],"questions":[],"needsHuman":false,"requirements":{"summary":"inbox"}}""");
        using var scope = AgentTestHost.Open(client);
        var orchestrator = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Orchestrator);

        await orchestrator.RunAsync(new AgentContext(Prompt, true), CancellationToken.None);

        Assert.Equal(2, client.Users.Count);
        Assert.Contains(Prompt, client.Users[1], StringComparison.Ordinal);
        Assert.DoesNotContain(BadReply, client.Users[1], StringComparison.Ordinal);
    }
}
