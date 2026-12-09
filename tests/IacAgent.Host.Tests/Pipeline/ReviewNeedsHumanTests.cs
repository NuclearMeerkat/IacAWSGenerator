using IacAgent.Core;
using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Pipeline;

/// <summary>
/// A review between attempts that still wants a person. In auto mode nobody can answer and the
/// developer has attempts left, so the run goes on and says why; an interactive run stops.
/// </summary>
public sealed class ReviewNeedsHumanTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("iacagent-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task RunAsync_AutoModeReviewNeedsHuman_ContinuesAndRecordsWhy()
    {
        var developer = new CountingDeveloper();
        var runner = RepairLoopFixture.CreateRunner(developer, new FailOnceGate(), orchestrator: new UndecidedReviewer());

        var result = await runner.RunAsync(RepairLoopFixture.Request(_directory), CancellationToken.None);

        Assert.Equal(RunOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, developer.Calls);
        var run = await File.ReadAllTextAsync(Path.Combine(_directory, "run.json"));
        Assert.Contains(RepairLoop.UndecidedInAutoMode, run, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_InteractiveReviewNeedsHuman_Stops()
    {
        var developer = new CountingDeveloper();
        var runner = RepairLoopFixture.CreateRunner(developer, new FailOnceGate(), orchestrator: new UndecidedReviewer());

        var result = await runner.RunAsync(RepairLoopFixture.Request(_directory) with { AutoApprove = false }, CancellationToken.None);

        Assert.Equal(RunOutcome.NeedsHuman, result.Outcome);
        Assert.Equal(1, developer.Calls);
    }

    /// <summary>Plans at the opening; asks for a person at every review.</summary>
    private sealed class UndecidedReviewer : IAgent
    {
        public string Name => "orchestrator";

        public AgentRole Role => AgentRole.Orchestrator;

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(context.GateResults is null
                ? new AgentResult([], RequirementsJson: """{"summary":"api"}""")
                : new AgentResult([], RequirementsJson: """{"summary":"api"}""", NeedsHuman: true));
        }
    }

    private sealed class FailOnceGate : IGate
    {
        private int _checks;

        public string Name => "once";

        public int Order => 1;

        public Task<GateResult> CheckAsync(Artifact artifact, CancellationToken cancellationToken)
        {
            _checks++;
            return Task.FromResult(_checks == 1
                ? new GateResult(Name, false, [new GateIssue("main.tf", 1, "first", "HIGH", "first attempt fails")])
                : new GateResult(Name, true, []));
        }
    }
}
