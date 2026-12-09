using IacAgent.Core;

namespace IacAgent.Plugins.Agents.Tests.Trio;

public sealed class DeveloperAgentTests
{
    [Fact]
    public async Task RunAsync_SystemPrompt_RequiresAnArchiveForTheLambdaPackage()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.Contains("data \"archive_file\"", client.LastSystem, StringComparison.Ordinal);
        Assert.Contains("filebase64sha256", client.LastSystem, StringComparison.Ordinal);
    }

    /// <summary>
    /// The prompt used to describe a hello API as "an HTTP API, one Lambda, its log group, and a
    /// small IAM role" — a leftover from the first benchmark task. It instructed the model to add a
    /// log group no prompt asked for, which is the behaviour the benchmark counts as
    /// over-engineering, so the suite was scoring models for obeying their own instructions.
    /// </summary>
    [Fact]
    public async Task RunAsync_SystemPrompt_NamesNoResourceToAddBeyondTheRequirements()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.DoesNotContain("log group", client.LastSystem!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hello API", client.LastSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Create only the resources the requirements name", client.LastSystem, StringComparison.Ordinal);
    }

    /// <summary>A revision arrives after every gate passed. It is a request, not advice, and has no issue list.</summary>
    [Fact]
    public async Task RunAsync_Revision_PresentsTheRequestWithoutAnEmptyIssueList()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var passed = new GateResult("checkov", true, [new GateIssue("main.tf", 1, "CKV_AWS_1", "LOW", "advisory", IsBlocking: false)]);
        var context = new AgentContext("hello", true, """{"summary":"api"}""", new Artifact(".", [new GeneratedFile("main.tf", "resource")]), [passed], DesignNotes: "REVISE: set memory_size to 128 on aws_lambda_function.api");

        await developer.RunAsync(context, CancellationToken.None);

        Assert.Contains("A reviewer asked for this change", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("memory_size", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("Gate issues:", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("Design notes:", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("CKV_AWS_1", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_Repair_ListsOnlyBlockingIssues()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var failed = new GateResult("checkov", false,
        [
            new GateIssue("main.tf", 3, "CKV_AWS_24", "HIGH", "SSH open"),
            new GateIssue("main.tf", 1, "CKV_AWS_1", "LOW", "advisory", IsBlocking: false),
        ]);
        var context = new AgentContext("hello", true, """{"summary":"api"}""", new Artifact(".", [new GeneratedFile("main.tf", "resource")]), [failed], DesignNotes: "Use one Lambda.");

        await developer.RunAsync(context, CancellationToken.None);

        Assert.Contains("Gate issues:", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("CKV_AWS_24", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("CKV_AWS_1:", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("Design notes:", client.LastUser, StringComparison.Ordinal);
    }

    /// <summary>"Tag every resource" put tags on aws_lambda_permission and failed validate (6 December, solo).</summary>
    [Theory]
    [InlineData("trio")]
    [InlineData("solo")]
    public async Task RunAsync_SystemPrompt_TagsThroughDefaultTagsNotEveryResource(string profile)
    {
        var client = new ScriptedChatClient("""{"assumptions":[],"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile(profile).Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.Contains("default_tags", client.LastSystem, StringComparison.Ordinal);
        Assert.DoesNotContain("Tag every resource", client.LastSystem, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("return every file you change complete", client.LastSystem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_InvalidJsonThenRepaired_ReturnsFiles()
    {
        var client = new ScriptedChatClient(
            "not json",
            """{"files":[{"path":"main.tf","content":"output \"hello\" { value = \"hello\" }\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext("hello", true, """{"summary":"api"}"""), CancellationToken.None);

        Assert.False(result.Failed);
        var file = Assert.Single(result.Files!);
        Assert.Equal("main.tf", file.RelativePath);
        Assert.Contains("hello", file.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_RepairMessage_OmitsAdvisoryIssues()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var results = new[]
        {
            new GateResult("checkov", false,
            [
                new GateIssue("main.tf", 1, "CKV_AWS_24", "UNKNOWN", "ssh", true),
                new GateIssue("main.tf", 2, "CKV2_AWS_5", "UNKNOWN", "unattached", false),
            ]),
        };

        await developer.RunAsync(new AgentContext("hello", true, """{"summary":"api"}""", null, results), CancellationToken.None);

        Assert.Contains("CKV_AWS_24", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("CKV2_AWS_5", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_RepairMessage_ListsOtherFilesAndDesignNotes()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);
        var context = new AgentContext(
            "hello",
            true,
            """{"summary":"api"}""",
            new Artifact("out", [new GeneratedFile("main.tf", "resource \"aws_s3_bucket\" \"bad\" {}\n")]),
            [new GateResult("validate", false, [new GateIssue("main.tf", 1, "terraform-validate", "error", "broken")])],
            ["variables.tf: aws_s3_bucket.data"],
            "Use one bucket.");

        await developer.RunAsync(context, CancellationToken.None);

        var notes = client.LastUser!.IndexOf("Design notes:", StringComparison.Ordinal);
        var requirements = client.LastUser.IndexOf("\"summary\"", StringComparison.Ordinal);
        var other = client.LastUser.IndexOf("Other files:", StringComparison.Ordinal);
        Assert.True(requirements >= 0 && requirements < notes);
        Assert.True(notes < other);
        Assert.Contains("Use one bucket.", client.LastUser, StringComparison.Ordinal);
        Assert.Contains("variables.tf: aws_s3_bucket.data", client.LastUser, StringComparison.Ordinal);
        Assert.DoesNotContain("File variables.tf:", client.LastUser, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_Temperature_ReachesTheChatClient()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client, temperature: 0.5f);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.Equal(0.5f, client.LastOptions?.Temperature);
    }

    [Fact]
    public async Task RunAsync_TemperatureNone_SendsNull()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.Null(client.LastOptions?.Temperature);
    }

    [Fact]
    public async Task RunAsync_PriceTable_FillsCostWhenTheProviderOmitsIt()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client, estimatedCost: 0.42m);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.Equal(0.42m, result.Tokens!.CostUsd);
    }

    [Fact]
    public async Task RunAsync_ReportedCost_WinsOverThePriceTable()
    {
        var client = new ScriptedChatClient("""{"files":[{"path":"main.tf","content":"ok\n"}]}""")
        {
            ReportedCost = 2,
        };
        using var scope = AgentTestHost.Open(client, estimatedCost: 0.42m);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.Equal(2m, result.Tokens!.CostUsd);
    }

    [Fact]
    public async Task RunAsync_InvalidJson_RetryDoesNotEchoTheReply()
    {
        const string marker = "UNIQUE-MALFORMED-BODY";
        var client = new ScriptedChatClient(marker, """{"files":[{"path":"main.tf","content":"ok\n"}]}""");
        using var scope = AgentTestHost.Open(client);
        var developer = scope.Profile("trio").Agents.Single(agent => agent.Role == AgentRole.Developer);

        var result = await developer.RunAsync(new AgentContext("hello", true), CancellationToken.None);

        Assert.False(result.Failed);
        Assert.Equal(2, client.Users.Count);
        Assert.DoesNotContain(marker, client.Users[1], StringComparison.Ordinal);
        Assert.Contains("5.0.0", client.LastSystem, StringComparison.Ordinal);
    }
}
