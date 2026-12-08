using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests.Solo;

public sealed class SoloDeveloperAgentTests
{
    [Fact]
    public async Task RunAsync_SystemPrompt_RequiresAnArchiveForTheLambdaPackage()
    {
        var client = new ScriptedChatClient("""{"assumptions":["region"],"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var solo = scope.Profile("solo").Agents.Single(agent => agent.Name == "solo-developer");

        await solo.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.Contains("data \"archive_file\"", client.LastSystem, StringComparison.Ordinal);
        Assert.Contains("filebase64sha256", client.LastSystem, StringComparison.Ordinal);
    }

    /// <summary>Solo carried the same hello-task leftover as the developer prompt. See DeveloperAgentTests.</summary>
    [Fact]
    public async Task RunAsync_SystemPrompt_NamesNoResourceToAddBeyondThePrompt()
    {
        var client = new ScriptedChatClient("""{"assumptions":["region"],"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var solo = scope.Profile("solo").Agents.Single(agent => agent.Name == "solo-developer");

        await solo.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.DoesNotContain("log group", client.LastSystem!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hello API", client.LastSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Create only the resources the prompt names", client.LastSystem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_FilesJson_ReturnsTheFileAndAssumptions()
    {
        var client = new ScriptedChatClient("""{"assumptions":["region is eu-central-1"],"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var solo = scope.Profile("solo").Agents.Single(agent => agent.Name == "solo-developer");

        var result = await solo.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.False(result.Failed);
        Assert.Equal("main.tf", Assert.Single(result.Files!).RelativePath);
        Assert.Contains("region is eu-central-1", result.Assumptions);
        Assert.Equal(ModelTier.Strong, scope.Router.LastTier);
    }
}
