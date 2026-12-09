using System.Text.Json;

using IacAgent.Cli;
using IacAgent.Core;
using IacAgent.Host;
using IacAgent.Host.Configuration;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Redaction;
using IacAgent.Plugins.Models;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IacAgent.Host.Tests.Pipeline;

public sealed class PipelineRunnerTests
{
    [Fact]
    public async Task RunAsync_KnownProfile_WritesSucceededRunJson()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(new RecordingAgent(["region stays at the account default"]));
            var result = await runner.RunAsync(Request(directory, endpoint: null), CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            var root = json.RootElement;

            Assert.Equal(RunOutcome.Succeeded, result.Outcome);
            Assert.Equal(3, root.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("trio", root.GetProperty("profile").GetString());
            Assert.Equal("hello", root.GetProperty("prompt").GetString());
            Assert.Equal("Succeeded", root.GetProperty("outcome").GetString());
            Assert.Equal("openrouter", root.GetProperty("models").GetProperty("provider").GetString());
            Assert.Equal("test-model", root.GetProperty("models").GetProperty("strong").GetString());
            Assert.Equal(0, root.GetProperty("tokens").GetProperty("input").GetInt32());
            Assert.Equal("region stays at the account default", root.GetProperty("assumptions")[0].GetString());
            Assert.Empty(root.GetProperty("iterations")[0].GetProperty("gates").EnumerateArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// The decision log is what stops the tool re-asking on the next run, so the pipeline has to
    /// reach <c>ContextStore</c> on its own rather than only in that type's own tests.
    /// </summary>
    [Fact]
    public async Task RunAsync_Assumptions_AreKeptInTheContextDirectory()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(new RecordingAgent(["region stays at the account default"]));
            await runner.RunAsync(Request(directory, endpoint: null), CancellationToken.None);

            var log = await File.ReadAllTextAsync(Path.Combine(directory, ".iacagent", "context", "decisions.md"));
            Assert.Contains("- region stays at the account default", log, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// A run that finds somebody else's Terraform says so and asks. The consent is informational —
    /// the ownership rules are what actually protect the files — so it is a yes-default question and
    /// not a gate.
    /// </summary>
    [Fact]
    public async Task RunAsync_ExistingTerraform_AsksBeforeAddingToIt()
    {
        await InDirectory(async directory =>
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "vpc.tf"), """resource "aws_vpc" "main" {}""");
            var interaction = new TestInteraction("y");
            var runner = CreateRunner(new MainFileAgent(), interaction: interaction);

            var result = await runner.RunAsync(Request(directory, null) with { AutoApprove = false }, CancellationToken.None);

            var asked = Assert.Single(interaction.Questions);
            Assert.Contains("already holds", asked, StringComparison.Ordinal);
            Assert.Contains("named none of them", asked, StringComparison.Ordinal);
            Assert.Equal(RunOutcome.Succeeded, result.Outcome);
        });
    }

    [Fact]
    public async Task RunAsync_UserDeclines_ChangesNothing()
    {
        await InDirectory(async directory =>
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "vpc.tf"), """resource "aws_vpc" "main" {}""");
            var runner = CreateRunner(new MainFileAgent(), interaction: new TestInteraction("n"));

            var result = await runner.RunAsync(Request(directory, null) with { AutoApprove = false }, CancellationToken.None);

            Assert.Equal(RunOutcome.Cancelled, result.Outcome);
            Assert.False(File.Exists(Path.Combine(directory, "main.tf")));
            Assert.Equal("""resource "aws_vpc" "main" {}""", await File.ReadAllTextAsync(Path.Combine(directory, "vpc.tf")));
        });
    }

    [Fact]
    public async Task RunAsync_AutoApprove_DoesNotAsk()
    {
        await InDirectory(async directory =>
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "vpc.tf"), """resource "aws_vpc" "main" {}""");
            var interaction = new TestInteraction();
            var runner = CreateRunner(new MainFileAgent(), interaction: interaction);

            await runner.RunAsync(Request(directory, null), CancellationToken.None);

            Assert.Empty(interaction.Questions);
        });
    }

    /// <summary>
    /// A brownfield run can pass while findings remain in files it was right not to touch, so the
    /// record has to carry the difference or a reader takes "Succeeded" for "the project is clean".
    /// </summary>
    [Fact]
    public async Task RunAsync_ExistingTerraform_IsRecordedInRunJson()
    {
        await InDirectory(async directory =>
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "vpc.tf"), """resource "aws_vpc" "main" {}""");
            var runner = CreateRunner(new MainFileAgent());

            await runner.RunAsync(Request(directory, null), CancellationToken.None);

            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            var existing = json.RootElement.GetProperty("existing");
            Assert.Equal(1, existing.GetProperty("files").GetInt32());
            Assert.Equal(1, existing.GetProperty("resources").GetInt32());
            Assert.Equal(0, existing.GetProperty("named").GetInt32());
        });
    }

    [Fact]
    public async Task RunAsync_EmptyDirectory_RecordsNoExistingSection()
    {
        await InDirectory(async directory =>
        {
            var runner = CreateRunner(new MainFileAgent());

            await runner.RunAsync(Request(directory, null), CancellationToken.None);

            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            Assert.False(json.RootElement.TryGetProperty("existing", out _));
        });
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_EndpointSet_RecordsLocalProvider()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(new RecordingAgent([]));
            await runner.RunAsync(Request(directory, "http://127.0.0.1:11434"), CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));

            Assert.Equal("local", json.RootElement.GetProperty("models").GetProperty("provider").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_UnknownProfile_WritesConfigError()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(new RecordingAgent([]));
            var result = await runner.RunAsync(Request(directory, null) with { Profile = "solo" }, CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));

            Assert.Equal(RunOutcome.ConfigError, result.Outcome);
            Assert.Equal("ConfigError", json.RootElement.GetProperty("outcome").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_UnknownProfile_DoesNotReadToolVersions()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var processes = new CountingProcessRunner();
            var runner = CreateRunner(new RecordingAgent([]), processes: processes);
            await runner.RunAsync(Request(directory, null) with { Profile = "missing" }, CancellationToken.None);

            Assert.Empty(processes.FileNames);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_Gates_RunInAscendingOrder()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var gates = new IGate[]
            {
                new NamedGate("later", 20, true),
                new NamedGate("earlier", 10, false),
            };
            var runner = CreateRunner(new RecordingAgent([]), gates);
            var result = await runner.RunAsync(Request(directory, null), CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            var names = json.RootElement.GetProperty("iterations")[0].GetProperty("gates").EnumerateArray()
                .Select(gate => gate.GetProperty("name").GetString() ?? string.Empty)
                .ToArray();

            Assert.Equal(RunOutcome.GateFailed, result.Outcome);
            Assert.Equal(["earlier", "later"], names);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Generate_StubProfile_DoesNotRequireApiKeyInRunJson()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var code = await Application.RunAsync(
                ["generate", "hello from cli", "--profile", "missing", "--out", directory, "--model-strong", "cli-model"]);
            var json = await File.ReadAllTextAsync(Path.Combine(directory, "run.json"));
            var key = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");

            Assert.Equal(ExitCodes.ConfigError, code);
            Assert.Contains("\"outcome\": \"ConfigError\"", json, StringComparison.Ordinal);
            Assert.Contains("\"strong\": \"cli-model\"", json, StringComparison.Ordinal);
            Assert.Contains("hello from cli", json, StringComparison.Ordinal);
            if (!string.IsNullOrEmpty(key))
            {
                Assert.True(!json.Contains(key, StringComparison.Ordinal), "run.json contains the API key.");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GetModelId_EmptyCheap_UsesStrongModel()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ModelConnection("strong-id", null, null));
        services.AddModels(new ConfigurationBuilder().Build());

        var id = services.BuildServiceProvider().GetRequiredService<IModelRouter>().GetModelId(ModelTier.Cheap);

        Assert.Equal("strong-id", id);
    }

    [Fact]
    public void For_GateFailed_Returns10()
    {
        Assert.Equal(10, ExitCodes.For(RunOutcome.GateFailed));
        Assert.Equal(11, ExitCodes.For(RunOutcome.BudgetExceeded));
        Assert.Equal(12, ExitCodes.For(RunOutcome.NeedsHuman));
        Assert.Equal(13, ExitCodes.For(RunOutcome.Declined));
        Assert.Equal(20, ExitCodes.For(RunOutcome.ConfigError));
        Assert.Equal(1, ExitCodes.For(RunOutcome.Error));
        Assert.Equal(1, ExitCodes.For(RunOutcome.Cancelled));
    }

    [Fact]
    public async Task RunAsync_AgentThrows_WritesRedactedErrorAndRethrows()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(
                new ThrowingAgent("AKIAIOSFODNN7EXAMPLE broke\nsecond line"),
                rules: [new AwsAccessKeyRedactionRule()]);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync(Request(directory, null), CancellationToken.None));
            var json = await File.ReadAllTextAsync(Path.Combine(directory, "run.json"));
            using var document = JsonDocument.Parse(json);

            Assert.Equal("AKIAIOSFODNN7EXAMPLE broke", exception.Message.Split('\n')[0]);
            Assert.Equal("Error", document.RootElement.GetProperty("outcome").GetString());
            Assert.Equal("[redacted] broke", document.RootElement.GetProperty("error").GetString());
            Assert.DoesNotContain("AKIAIOSFODNN7EXAMPLE", json, StringComparison.Ordinal);
            Assert.DoesNotContain("second line", json, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_Cancelled_WritesCancelledAndRethrows()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            var runner = CreateRunner(new CancellingAgent());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(Request(directory, null), cancellation.Token));
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));

            Assert.Equal("Cancelled", document.RootElement.GetProperty("outcome").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_RunJson_MatchesSnapshot()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            var runner = CreateRunner(new ResourceAgent(), [new AdvisoryOnlyGate()]);
            await runner.RunAsync(Request(directory, null), CancellationToken.None);
            var json = await File.ReadAllTextAsync(Path.Combine(directory, "run.json"));

            await VerifyJson(json).ScrubMembers("runId", "startedAtUtc", "durationMs");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_StaleFileInOutput_IsNotGated()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "old.tf"), "stale");
            var runner = CreateRunner(new MainFileAgent(), [new DirectoryNameGate()]);
            var result = await runner.RunAsync(Request(directory, null), CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            var runId = json.RootElement.GetProperty("runId").GetString() ?? string.Empty;

            Assert.Equal(RunOutcome.Succeeded, result.Outcome);
            Assert.True(File.Exists(Path.Combine(directory, "old.tf")));
            Assert.False(Directory.Exists(Path.Combine(Path.GetTempPath(), "iacagent", runId)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_UserFileOutsidePreviousList_Survives()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "run.json"), """{"files":["main.tf"]}""");
            await File.WriteAllTextAsync(Path.Combine(directory, "notes.txt"), "keep");
            await File.WriteAllTextAsync(Path.Combine(directory, "main.tf"), "old");
            var runner = CreateRunner(new MainFileAgent());
            await runner.RunAsync(Request(directory, null), CancellationToken.None);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "run.json")));
            var files = json.RootElement.GetProperty("files").EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToArray();

            Assert.Equal("keep", await File.ReadAllTextAsync(Path.Combine(directory, "notes.txt")));
            Assert.Equal("fresh\n", await File.ReadAllTextAsync(Path.Combine(directory, "main.tf")));
            Assert.Equal(["main.tf"], files);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static PipelineRunner CreateRunner(
        IAgent agent,
        IReadOnlyList<IGate>? gates = null,
        IEnumerable<IRedactionRule>? rules = null,
        IProcessRunner? processes = null,
        IUserInteraction? interaction = null)
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var catalog = new ProfileCatalog([new FakeProfile("trio", agent)]);
        return new PipelineRunner(
            catalog,
            gates ?? [],
            services,
            NullLogger<PipelineRunner>.Instance,
            new IdleRouter(),
            rules ?? [],
            processes ?? new QuietProcessRunner(),
            interaction ?? new TestInteraction());
    }

    private static GenerateRequest Request(string directory, string? endpoint)
    {
        return new GenerateRequest("hello", "trio", directory, "test-model", null, endpoint, 3, null, true);
    }

    private sealed class CountingProcessRunner : IProcessRunner
    {
        public List<string> FileNames { get; } = [];

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
        {
            FileNames.Add(fileName);
            return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty));
        }
    }

    private sealed class FakeProfile(string name, IAgent agent) : IProfileDefinition
    {
        public string Name => name;

        public PipelineProfile Build(IServiceProvider services)
        {
            return new PipelineProfile(Name, [agent], new LoopPolicy());
        }
    }

    private sealed class RecordingAgent(IReadOnlyList<string> assumptions) : IAgent
    {
        public string Name => "recording";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AgentResult(assumptions));
        }
    }

    private sealed class IdleRouter : IModelRouter
    {
        public Microsoft.Extensions.AI.IChatClient GetClient(ModelTier tier)
        {
            throw new NotSupportedException();
        }

        public string GetModelId(ModelTier tier)
        {
            return "test-model";
        }

        public Microsoft.Extensions.AI.ChatOptions CreateChatOptions()
        {
            return new Microsoft.Extensions.AI.ChatOptions();
        }

        public decimal? EstimateCostUsd(string modelId, int inputTokens, int outputTokens)
        {
            return null;
        }
    }

    private sealed class ThrowingAgent(string message) : IAgent
    {
        public string Name => "throwing";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class CancellingAgent : IAgent
    {
        public string Name => "cancelling";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new AgentResult([]));
        }
    }

    private sealed class ResourceAgent : IAgent
    {
        public string Name => "resources";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            const string content = """
                resource "aws_s3_bucket" "logs" {}
                # resource "aws_vpc" "commented" {}
                data "aws_ami" "ubuntu" {}
                resource "aws_lambda_function" "hello" {}
                """;
            return Task.FromResult(new AgentResult([], Files: [new GeneratedFile("main.tf", content)]));
        }
    }

    private sealed class AdvisoryOnlyGate : IGate
    {
        public string Name => "checkov";

        public int Order => 20;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            return Task.FromResult(new GateResult(Name, true, [new GateIssue("main.tf", 1, "CKV2_AWS_5", "UNKNOWN", "unattached", false)]));
        }
    }

    private sealed class MainFileAgent : IAgent
    {
        public string Name => "main-file";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AgentResult([], Files: [new GeneratedFile("main.tf", "fresh\n")]));
        }
    }

    private sealed class DirectoryNameGate : IGate
    {
        public string Name => "directory";

        public int Order => 1;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            var names = Directory.GetFiles(artifact.Directory, "*.tf").Select(Path.GetFileName).ToArray();
            var failed = names.Contains("old.tf", StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<GateIssue> issues = failed ? [new GateIssue("old.tf", 1, "stale", "HIGH", "old file was gated")] : [];
            return Task.FromResult(new GateResult(Name, !failed, issues));
        }
    }

    private sealed class NamedGate(string name, int order, bool passed) : IGate
    {
        public string Name => name;

        public int Order => order;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            var issues = passed ? Array.Empty<GateIssue>() : new[] { new GateIssue("main.tf", 1, "rule", "HIGH", "bad") };
            return Task.FromResult(new GateResult(name, passed, issues));
        }
    }
}
