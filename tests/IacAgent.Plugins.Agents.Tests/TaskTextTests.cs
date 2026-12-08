using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests;

/// <summary>
/// Every agent used to be handed either the user's words or the orchestrator's summary of them,
/// never both: <c>TerraformReply</c> sent <c>RequirementsJson ?? Prompt</c> and <c>AdviceAgent</c>
/// chose between them the same way. Since only <c>solo</c> runs without an orchestrator, that meant
/// solo read the request and every other profile read a summary, which handicapped them by
/// construction. These tests pin the opening of the message for every role that has one.
/// </summary>
public sealed class TaskTextTests
{
    private const string Prompt = "an inbox that accepts uploads at POST /uploads";
    private const string Requirements = """{"summary":"upload inbox","region":"eu-central-1"}""";
    private const string Files = """{"files":[{"path":"main.tf","content":"ok\n"}]}""";

    [Theory]
    [InlineData("trio", AgentRole.Developer)]
    [InlineData("solo", AgentRole.Developer)]
    [InlineData("trio", AgentRole.Orchestrator)]
    public async Task RunAsync_SendsThePromptAndTheRequirements(string profile, AgentRole role)
    {
        var client = new ScriptedChatClient(Files, Files);
        using var scope = AgentTestHost.Open(client);
        var agent = scope.Profile(profile).Agents.First(candidate => candidate.Role == role);

        await agent.RunAsync(new AgentContext(Prompt, true, Requirements), CancellationToken.None);

        Assert.Contains(Prompt, client.LastUser!, StringComparison.Ordinal);
        Assert.Contains("upload inbox", client.LastUser, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("architect")]
    [InlineData("finops-explainer")]
    public async Task RunAsync_Advisor_SendsThePromptAndTheRequirements(string name)
    {
        var client = new ScriptedChatClient("One API and one Lambda.");
        using var scope = AgentTestHost.Open(client);
        var advisor = scope.Profile("full").Agents.Single(agent => agent.Name == name);

        await advisor.RunAsync(new AgentContext(Prompt, true, Requirements), CancellationToken.None);

        Assert.Contains(Prompt, client.LastUser!, StringComparison.Ordinal);
        Assert.Contains("upload inbox", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_Reviewer_SendsThePromptAlongsideTheFindings()
    {
        var client = new ScriptedChatClient("Looks fine.");
        using var scope = AgentTestHost.Open(client);
        var reviewer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Reviewer);
        var results = new[]
        {
            new GateResult("checkov", true, [new GateIssue("main.tf", 3, "CKV2_AWS_6", "UNKNOWN", "no access block", false)]),
        };

        await reviewer.RunAsync(new AgentContext(Prompt, true, Requirements, null, results), CancellationToken.None);

        Assert.Contains(Prompt, client.LastUser!, StringComparison.Ordinal);
        Assert.Contains("CKV2_AWS_6", client.LastUser, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "Mode: auto")]
    [InlineData(false, "Mode: interactive")]
    public async Task RunAsync_NamesTheMode(bool autoApprove, string expected)
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext(Prompt, autoApprove, Requirements), CancellationToken.None);

        Assert.Contains(expected, client.LastUser!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_Brief_FollowsTheRequirements()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var context = new AgentContext(Prompt, true, Requirements, Brief: "Write the queue and its policy only.");

        await developer.RunAsync(context, CancellationToken.None);

        var requirements = client.LastUser!.IndexOf("upload inbox", StringComparison.Ordinal);
        var brief = client.LastUser.IndexOf("Write the queue", StringComparison.Ordinal);
        Assert.True(requirements >= 0 && brief > requirements);
    }

    /// <summary>
    /// A resource the run did not create is named so the developer can use it, and marked when the
    /// request named it, because only then may it be changed. See <c>ExistingConfiguration</c>.
    /// </summary>
    [Fact]
    public async Task RunAsync_ExistingConfiguration_NamesWhatIsAlreadyThere()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var existing = new ExistingConfiguration(
            ["vpc.tf"],
            ["aws_vpc.main", "aws_s3_bucket.uploads"],
            ["aws_s3_bucket.uploads"]);

        await developer.RunAsync(new AgentContext(Prompt, true, Requirements, Existing: existing), CancellationToken.None);

        Assert.Contains("aws_vpc.main", client.LastUser!, StringComparison.Ordinal);
        Assert.Contains("aws_s3_bucket.uploads  (named in the request)", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("aws_vpc.main  (named", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_NoExistingConfiguration_SaysNothingAboutIt()
    {
        var client = new ScriptedChatClient(Files);
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext(Prompt, true, Requirements, Existing: ExistingConfiguration.None), CancellationToken.None);

        Assert.DoesNotContain("already held Terraform", client.LastUser!, StringComparison.Ordinal);
    }
}
