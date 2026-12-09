using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Tools;

namespace IacAgent.Host.Tests.Tools;

/// <summary>
/// The checking tools must see the draft the way the gate will see the answer: the draft laid over
/// the configuration as it stands. In the 9 December pilot they read the workspace instead, which
/// holds the previous attempt, and a developer that had fixed its error was told it was still there.
/// </summary>
public sealed class AgentToolboxTests : IDisposable
{
    private readonly string _workspace = Directory.CreateTempSubdirectory("iacagent-toolbox-").FullName;
    private readonly RecordingGate _gate = new();

    public void Dispose()
    {
        Directory.Delete(_workspace, recursive: true);
    }

    [Fact]
    public async Task ValidateAsync_Draft_GateSeesTheDraftNotThePreviousAttempt()
    {
        Write("main.tf", "previous attempt");

        await Toolbox().ValidateAsync([new GeneratedFile("main.tf", "fixed"), new GeneratedFile("handler.py", "def handler(e, c): pass")], CancellationToken.None);

        Assert.Equal("fixed", _gate.Seen["main.tf"]);
        Assert.True(_gate.Seen.ContainsKey("handler.py"));
        Assert.Equal("previous attempt", File.ReadAllText(Path.Combine(_workspace, "main.tf")));
        Assert.False(Directory.Exists(_gate.Directory), "the scratch copy is removed");
    }

    /// <summary>The host merges an answer over the previous files by path, so a file left out is checked as it stands.</summary>
    [Fact]
    public async Task ValidateAsync_FilesLeftOut_AreCheckedAsTheyStand()
    {
        Write("variables.tf", "variable \"x\" {}");

        await Toolbox().ValidateAsync([new GeneratedFile("main.tf", "new")], CancellationToken.None);

        Assert.Equal("variable \"x\" {}", _gate.Seen["variables.tf"]);
        Assert.Equal("new", _gate.Seen["main.tf"]);
    }

    /// <summary>Terraform calls an empty folder valid; that answer is how an unsent first draft came back clean.</summary>
    [Fact]
    public async Task ValidateAsync_NothingWrittenAndNoDraft_SaysThereIsNothingToCheck()
    {
        var result = await Toolbox().ValidateAsync([], CancellationToken.None);

        Assert.Contains("no Terraform to check", result.Text, StringComparison.Ordinal);
        Assert.Equal(0, _gate.Runs);
    }

    /// <summary>The workspace does not change while the agent drafts; a changed draft is a new question.</summary>
    [Fact]
    public async Task ValidateAsync_ChangedDraft_RunsAgainAndSameDraftDoesNot()
    {
        var toolbox = Toolbox();

        await toolbox.ValidateAsync([new GeneratedFile("main.tf", "one")], CancellationToken.None);
        var repeated = await toolbox.ValidateAsync([new GeneratedFile("main.tf", "one")], CancellationToken.None);
        await toolbox.ValidateAsync([new GeneratedFile("main.tf", "two")], CancellationToken.None);

        Assert.False(repeated.Ran);
        Assert.Equal(2, _gate.Runs);
        Assert.Equal("two", _gate.Seen["main.tf"]);
    }

    [Fact]
    public async Task ValidateAsync_PathOutsideTheProject_IsRefusedWithoutRunningTheGate()
    {
        var result = await Toolbox().ValidateAsync([new GeneratedFile("../escape.tf", "x")], CancellationToken.None);

        Assert.Contains("relative to the project", result.Text, StringComparison.Ordinal);
        Assert.Equal(0, _gate.Runs);
    }

    [Fact]
    public async Task ScanSecurityAsync_Draft_GateSeesTheDraft()
    {
        Write("main.tf", "previous attempt");

        await Toolbox(KnownGates.Checkov).ScanSecurityAsync([new GeneratedFile("main.tf", "fixed")], CancellationToken.None);

        Assert.Equal("fixed", _gate.Seen["main.tf"]);
    }

    /// <summary>A reviewer has no draft: with no files it scans what was written.</summary>
    [Fact]
    public async Task ScanSecurityAsync_NoDraft_ScansTheConfigurationAsItStands()
    {
        Write("main.tf", "written");

        await Toolbox(KnownGates.Checkov).ScanSecurityAsync([], CancellationToken.None);

        Assert.Equal("written", _gate.Seen["main.tf"]);
    }

    [Fact]
    public void Create_NoFilesBeforeTheRun_DoesNotOfferReadProjectFile()
    {
        var developer = new DeveloperStub();

        var greenfield = RoleTools.Create(developer, Request(ExistingConfiguration.None), _workspace, [], new NoProcesses())!;
        var existing = RoleTools.Create(developer, Request(new ExistingConfiguration(["network.tf"], [], [])), _workspace, [], new NoProcesses())!;

        Assert.DoesNotContain(ToolPolicy.Names.ReadProjectFile, greenfield.Available);
        Assert.Contains(ToolPolicy.Names.Validate, greenfield.Available);
        Assert.Contains(ToolPolicy.Names.ReadProjectFile, existing.Available);
    }

    private AgentToolbox Toolbox(string gate = KnownGates.Validate)
    {
        _gate.GateName = gate;
        return new AgentToolbox([_gate], new NoProcesses(), _workspace, ExistingConfiguration.None, ToolPolicy.Default);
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

    private sealed class RecordingGate : IGate
    {
        public string GateName { get; set; } = KnownGates.Validate;

        public string Name => GateName;

        public int Order => 10;

        public int Runs { get; private set; }

        public string? Directory { get; private set; }

        public Dictionary<string, string> Seen { get; } = new(StringComparer.Ordinal);

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            Runs++;
            Directory = artifact.Directory;
            Seen.Clear();
            foreach (var path in System.IO.Directory.EnumerateFiles(artifact.Directory))
            {
                Seen[Path.GetFileName(path)] = File.ReadAllText(path);
            }

            return Task.FromResult(new GateResult(Name, true, []));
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
