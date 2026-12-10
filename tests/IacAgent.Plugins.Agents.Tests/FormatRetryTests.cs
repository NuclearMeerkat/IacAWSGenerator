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

    /// <summary>In the pilot six developer answers had no files JSON and nothing recorded what they were instead.</summary>
    [Fact]
    public async Task Developer_NoFilesJsonAfterRetry_FailureQuotesTheStartOfBothReplies()
    {
        var client = new ScriptedChatClient(BadReply, "I checked the configuration and it is valid.");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext(Prompt, true), CancellationToken.None);

        Assert.True(result.Failed);
        Assert.Contains("did not return a files JSON object", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains(BadReply, result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("I checked the configuration and it is valid.", result.FailureMessage, StringComparison.Ordinal);
    }

    /// <summary>
    /// With tools a response holds every round trip. A developer that wrote its files JSON beside a
    /// tool call and again as its answer used to be read as two objects back to back, and rejected.
    /// </summary>
    [Fact]
    public async Task Developer_FilesJsonInTwoRoundTrips_ReadsTheFinalAnswer()
    {
        const string early = """{"files":[{"path":"main.tf","content":"draft\n"}]}""";
        const string final = """{"files":[{"path":"main.tf","content":"final\n"}]}""";
        var client = new RoundTripChatClient(early, final);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext(Prompt, true), CancellationToken.None);

        Assert.False(result.Failed, result.FailureMessage);
        Assert.Equal("final\n", Assert.Single(result.Files!).Content);
        Assert.Equal(1, client.Calls);
    }

    /// <summary>A long reply that starts as a valid files object was rejected for what came after it, so both ends are kept.</summary>
    [Fact]
    public async Task Developer_LongInvalidReply_FailureQuotesBothEnds()
    {
        var reply = """{"files":[{"path":"main.tf","content":"" """ + new string('x', 2000) + "\"}]} Here is a summary of what I built.";
        var client = new ScriptedChatClient(reply, reply);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext(Prompt, true), CancellationToken.None);

        Assert.True(result.Failed);
        Assert.Contains("began \"{\"files\"", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("Here is a summary of what I built.\" (", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains($"({reply.Length} chars)", result.FailureMessage, StringComparison.Ordinal);
    }
}
