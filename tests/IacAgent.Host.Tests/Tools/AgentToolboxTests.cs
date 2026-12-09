using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Configuration;
using IacAgent.Host.Tools;

namespace IacAgent.Host.Tests.Tools;

/// <summary>
/// check must give the draft the verdict the gates are about to give it: the draft laid over the
/// configuration as it stands, every gate, only what blocks. In the 9 December pilot the tools read
/// the workspace instead, which holds the previous attempt, and a developer that had fixed its error
/// was told it was still there.
/// </summary>
public sealed class AgentToolboxTests : IDisposable
{
    private readonly string _workspace = Directory.CreateTempSubdirectory("iacagent-toolbox-").FullName;

    public void Dispose()
    {
        Directory.Delete(_workspace, recursive: true);
    }

    [Fact]
    public async Task CheckAsync_Draft_GatesSeeTheDraftNotThePreviousAttempt()
    {
        Write("main.tf", "previous attempt");
        var validate = new RecordingGate(KnownGates.Validate, 10);

        await Toolbox(validate).CheckAsync([new GeneratedFile("main.tf", "fixed"), new GeneratedFile("handler.py", "def handler(e, c): pass")], CancellationToken.None);

        Assert.Equal("fixed", validate.Seen["main.tf"]);
        Assert.True(validate.Seen.ContainsKey("handler.py"));
        Assert.Equal("previous attempt", File.ReadAllText(Path.Combine(_workspace, "main.tf")));
        Assert.False(Directory.Exists(validate.Directory), "the scratch copy is removed");
    }

    /// <summary>The host merges an answer over the previous files by path, so a file left out is checked as it stands.</summary>
    [Fact]
    public async Task CheckAsync_FilesLeftOut_AreCheckedAsTheyStand()
    {
        Write("variables.tf", "variable \"x\" {}");
        var validate = new RecordingGate(KnownGates.Validate, 10);

        await Toolbox(validate).CheckAsync([new GeneratedFile("main.tf", "new")], CancellationToken.None);

        Assert.Equal("variable \"x\" {}", validate.Seen["variables.tf"]);
        Assert.Equal("new", validate.Seen["main.tf"]);
    }

    [Fact]
    public async Task CheckAsync_RunsEveryGateInOrder()
    {
        var order = new List<string>();
        var validate = new RecordingGate(KnownGates.Validate, 10, order);
        var checkov = new RecordingGate(KnownGates.Checkov, 20, order);
        var infracost = new RecordingGate(KnownGates.Infracost, 30, order);

        await Toolbox(validate, checkov, infracost).CheckAsync([new GeneratedFile("main.tf", "x")], CancellationToken.None);

        Assert.Equal([KnownGates.Validate, KnownGates.Checkov, KnownGates.Infracost], order);
    }

    /// <summary>A repair sends only blocking issues; advisory findings shown to a developer read as things to add.</summary>
    [Fact]
    public async Task CheckAsync_MixedFindings_ReportsOnlyTheBlockingOnes()
    {
        var checkov = new RecordingGate(KnownGates.Checkov, 20)
        {
            Issues =
            [
                new GateIssue("main.tf", 4, "CKV_AWS_24", "error", "SSH is open to the world"),
                new GateIssue("main.tf", 9, "CKV_AWS_117", "error", "Lambda is not in a VPC", IsBlocking: false),
            ],
        };

        var result = await Toolbox(checkov).CheckAsync([new GeneratedFile("main.tf", "x")], CancellationToken.None);

        Assert.Contains("SSH is open to the world", result.Text, StringComparison.Ordinal);
        Assert.Contains("main.tf:4", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("VPC", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckAsync_EveryGatePasses_SaysSoAndThatNothingWasSubmitted()
    {
        var result = await Toolbox(new RecordingGate(KnownGates.Validate, 10)).CheckAsync([new GeneratedFile("main.tf", "x")], CancellationToken.None);

        Assert.Contains("Every gate passes", result.Text, StringComparison.Ordinal);
        Assert.Contains("Nothing has been submitted", result.Text, StringComparison.Ordinal);
    }

    /// <summary>The cost gate prices at the task's load; without the usage file the tool would price a different bill.</summary>
    [Fact]
    public async Task CheckAsync_MeteredResource_PricesAtTheTasksLoad()
    {
        var infracost = new RecordingGate(KnownGates.Infracost, 30);

        await Toolbox(infracost).CheckAsync([new GeneratedFile("main.tf", "resource \"aws_sqs_queue\" \"orders\" {}\n")], CancellationToken.None);

        Assert.Contains("monthly_requests: 10000", infracost.Seen[InfracostUsage.UsageFile], StringComparison.Ordinal);
    }

    /// <summary>A finding in a file the run may not touch is set aside by the loop, so the tool must not report it either.</summary>
    [Fact]
    public async Task CheckAsync_FindingInAFileThatExistedBefore_IsNotReported()
    {
        Write("network.tf", "resource \"aws_vpc\" \"main\" {}");
        var checkov = new RecordingGate(KnownGates.Checkov, 20)
        {
            Issues = [new GateIssue("network.tf", 1, "CKV_AWS_24", "error", "SSH is open to the world")],
        };
        var existing = new ExistingConfiguration(["network.tf"], ["aws_vpc.main"], []);

        var result = await Toolbox(existing, checkov).CheckAsync([new GeneratedFile("main.tf", "x")], CancellationToken.None);

        Assert.Contains("Every gate passes", result.Text, StringComparison.Ordinal);
    }

    /// <summary>The workspace does not change while the agent drafts; a changed draft is a new question.</summary>
    [Fact]
    public async Task CheckAsync_ChangedDraft_RunsAgainAndSameDraftDoesNot()
    {
        var validate = new RecordingGate(KnownGates.Validate, 10);
        var toolbox = Toolbox(validate);

        await toolbox.CheckAsync([new GeneratedFile("main.tf", "one")], CancellationToken.None);
        var repeated = await toolbox.CheckAsync([new GeneratedFile("main.tf", "one")], CancellationToken.None);
        await toolbox.CheckAsync([new GeneratedFile("main.tf", "two")], CancellationToken.None);

        Assert.False(repeated.Ran);
        Assert.Equal(2, validate.Runs);
        Assert.Equal("two", validate.Seen["main.tf"]);
    }

    [Fact]
    public async Task CheckAsync_PathOutsideTheProject_IsRefusedWithoutRunningAGate()
    {
        var validate = new RecordingGate(KnownGates.Validate, 10);

        var result = await Toolbox(validate).CheckAsync([new GeneratedFile("../escape.tf", "x")], CancellationToken.None);

        Assert.Contains("relative to the project", result.Text, StringComparison.Ordinal);
        Assert.Equal(0, validate.Runs);
    }

    /// <summary>The log says what was passed and what came back, and never copies the draft itself.</summary>
    [Fact]
    public async Task Log_RecordsEachCallWithFileNamesAndTheAnswer()
    {
        var checkov = new RecordingGate(KnownGates.Checkov, 20)
        {
            Issues = [new GateIssue("main.tf", 4, "CKV_AWS_24", "error", "SSH is open to the world")],
        };
        var toolbox = Toolbox(checkov);
        var draft = new List<GeneratedFile> { new("main.tf", "resource \"aws_security_group\" \"ssh\" {}"), new("handler.py", "pass") };

        await toolbox.CheckAsync(draft, CancellationToken.None);
        await toolbox.CheckAsync(draft, CancellationToken.None);

        Assert.Equal(2, toolbox.Log.Count);
        var first = toolbox.Log[0];
        Assert.Equal(ToolPolicy.Names.Check, first.Tool);
        Assert.Equal("main.tf (38 chars), handler.py (4 chars)", first.Input);
        Assert.Contains("SSH is open to the world", first.Answer, StringComparison.Ordinal);
        Assert.True(first.Ran);
        Assert.False(toolbox.Log[1].Ran);
        Assert.DoesNotContain("aws_security_group", first.Input, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_NoFilesBeforeTheRun_DoesNotOfferReadProjectFile()
    {
        var developer = new DeveloperStub();

        var greenfield = RoleTools.Create(developer, Request(ExistingConfiguration.None), _workspace, [], new NoProcesses(), UsageLoad.Small)!;
        var existing = RoleTools.Create(developer, Request(new ExistingConfiguration(["network.tf"], [], [])), _workspace, [], new NoProcesses(), UsageLoad.Small)!;

        Assert.DoesNotContain(ToolPolicy.Names.ReadProjectFile, greenfield.Available);
        Assert.Contains(ToolPolicy.Names.Check, greenfield.Available);
        Assert.Contains(ToolPolicy.Names.ReadProjectFile, existing.Available);
    }

    private AgentToolbox Toolbox(params IGate[] gates)
    {
        return Toolbox(ExistingConfiguration.None, gates);
    }

    private AgentToolbox Toolbox(ExistingConfiguration existing, params IGate[] gates)
    {
        return new AgentToolbox(gates, new NoProcesses(), _workspace, existing, ToolPolicy.Default, UsageLoad.Internal);
    }

    private static GenerateRequest Request(ExistingConfiguration existing)
    {
        return new GenerateRequest("hello", "full", "out", "test-model", null, null, 1, null, true)
        {
            Tools = ToolPolicy.Default,
            Existing = existing,
        };
    }

    private void Write(string name, string content)
    {
        File.WriteAllText(Path.Combine(_workspace, name), content);
    }

    private sealed class RecordingGate(string name, int order, List<string>? log = null) : IGate
    {
        public string Name => name;

        public int Order => order;

        public IReadOnlyList<GateIssue> Issues { get; init; } = [];

        public int Runs { get; private set; }

        public string? Directory { get; private set; }

        public Dictionary<string, string> Seen { get; } = new(StringComparer.Ordinal);

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            Runs++;
            log?.Add(name);
            Directory = artifact.Directory;
            Seen.Clear();
            foreach (var path in System.IO.Directory.EnumerateFiles(artifact.Directory))
            {
                Seen[Path.GetFileName(path)] = File.ReadAllText(path);
            }

            return Task.FromResult(new GateResult(Name, !Issues.Any(issue => issue.IsBlocking), Issues));
        }
    }

    private sealed class DeveloperStub : IAgent
    {
        public string Name => "developer";

        public AgentRole Role => AgentRole.Developer;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class NoProcesses : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> args, string workingDirectory, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("No process should run.");
        }
    }
}
