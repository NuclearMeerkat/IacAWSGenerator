using IacAgent.Core;
using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Pipeline;

/// <summary>
/// When the review runs. An extra Strong-tier call per iteration is not free, so it is skipped
/// unless something changed that it could act on, and never on the first attempt — the orchestrator
/// has just run and has seen nothing since.
/// </summary>
public sealed class OrchestratorReviewTests
{
    private static readonly GateResult Passed = new("checkov", true, []);
    private static readonly GateResult Failed = new("validate", false, [new GateIssue("main.tf", 1, "terraform-validate", "error", "broken", true)]);

    [Fact]
    public void Warranted_FirstAttempt_IsNot()
    {
        Assert.False(OrchestratorReview.Warranted(repairs: 0, [], newAssumptions: false, revisionAsked: false));
        Assert.False(OrchestratorReview.Warranted(repairs: 0, [Failed], newAssumptions: true, revisionAsked: true));
    }

    [Fact]
    public void Warranted_GateFailed_Is()
    {
        Assert.True(OrchestratorReview.Warranted(repairs: 1, [Failed], newAssumptions: false, revisionAsked: false));
    }

    /// <summary>
    /// An assumption is how an agent says it chose something nobody asked it to choose. That is
    /// exactly what the orchestrator is there to second-guess.
    /// </summary>
    [Fact]
    public void Warranted_NewAssumptions_Is()
    {
        Assert.True(OrchestratorReview.Warranted(repairs: 1, [Passed], newAssumptions: true, revisionAsked: false));
    }

    [Fact]
    public void Warranted_RevisionAsked_Is()
    {
        Assert.True(OrchestratorReview.Warranted(repairs: 1, [Passed], newAssumptions: false, revisionAsked: true));
    }

    /// <summary>
    /// Everything passed, nothing was assumed, nobody asked for a revision: a review would only
    /// restate the plan back to itself and charge for it.
    /// </summary>
    [Fact]
    public void Warranted_NothingChanged_IsNot()
    {
        Assert.False(OrchestratorReview.Warranted(repairs: 2, [Passed], newAssumptions: false, revisionAsked: false));
    }

    [Fact]
    public async Task RunAsync_NoOrchestrator_KeepsThePlanAndSpendsNothing()
    {
        var review = new OrchestratorReview(NullLogger.Instance, 3);

        var verdict = await review.RunAsync(
            Profile([]),
            Request(autoApprove: true),
            """{"summary":"first"}""",
            new Artifact("out", []),
            [Failed],
            [],
            CancellationToken.None);

        Assert.Equal("""{"summary":"first"}""", verdict.Requirements);
        Assert.Equal(0, verdict.Tokens.Input);
    }

    [Fact]
    public async Task RunAsync_RevisedPlan_IsUsedFromHere()
    {
        var orchestrator = new ScriptedOrchestrator("""{"summary":"second"}""", ["switched to an HTTP API"]);
        var review = new OrchestratorReview(NullLogger.Instance, 3);
        var assumptions = new List<string>();

        var verdict = await review.RunAsync(
            Profile([orchestrator]),
            Request(autoApprove: true),
            """{"summary":"first"}""",
            new Artifact("out", []),
            [Failed],
            assumptions,
            CancellationToken.None);

        Assert.Equal("""{"summary":"second"}""", verdict.Requirements);
        Assert.Contains("switched to an HTTP API", assumptions);
    }

    /// <summary>
    /// The review is shown the assumptions so far and the model restates them, so only what is new
    /// is kept. A real run showed the log growing by its own length every iteration.
    /// </summary>
    [Fact]
    public async Task RunAsync_ModelRestatesWhatItWasShown_OnlyTheNewAssumptionIsKept()
    {
        var orchestrator = new ScriptedOrchestrator(
            """{"summary":"x"}""",
            ["region defaults to us-east-1", "one bucket per request", "tags are not supported here"]);
        var review = new OrchestratorReview(NullLogger.Instance, 3);
        var assumptions = new List<string> { "region defaults to us-east-1", "one bucket per request" };

        await review.RunAsync(Profile([orchestrator]), Request(autoApprove: true), null, new Artifact("out", []), [Failed], assumptions, CancellationToken.None);

        Assert.Equal(
            ["region defaults to us-east-1", "one bucket per request", "tags are not supported here"],
            assumptions);
    }

    /// <summary>
    /// A review that cannot produce a plan is not a failed run. The plan that got this far is still
    /// the plan, and the gates still decide the outcome.
    /// </summary>
    [Fact]
    public async Task RunAsync_ReviewFailed_KeepsThePlan()
    {
        var orchestrator = new ScriptedOrchestrator(null, [], failed: true);
        var review = new OrchestratorReview(NullLogger.Instance, 3);

        var verdict = await review.RunAsync(
            Profile([orchestrator]),
            Request(autoApprove: true),
            """{"summary":"first"}""",
            new Artifact("out", []),
            [Failed],
            [],
            CancellationToken.None);

        Assert.Equal("""{"summary":"first"}""", verdict.Requirements);
        Assert.False(verdict.NeedsHuman);
    }

    /// <summary>
    /// In auto mode nothing can reach a person, so the review is told so and decides for itself.
    /// This is the half that runs in every benchmark.
    /// </summary>
    [Fact]
    public async Task RunAsync_AutoApprove_TellsTheOrchestratorNobodyCanBeAsked()
    {
        var orchestrator = new ScriptedOrchestrator("""{"summary":"second"}""", []);
        var review = new OrchestratorReview(NullLogger.Instance, 3);

        await review.RunAsync(Profile([orchestrator]), Request(autoApprove: true), null, new Artifact("out", []), [Failed], [], CancellationToken.None);

        Assert.True(orchestrator.LastContext!.AutoApprove);
    }

    /// <summary>
    /// Interactive runs may interrupt, but not without end. Past the limit the review still runs and
    /// simply stops asking.
    /// </summary>
    [Fact]
    public async Task RunAsync_PastTheQuestionLimit_StopsAskingButKeepsReviewing()
    {
        var orchestrator = new ScriptedOrchestrator("""{"summary":"x"}""", []);
        var review = new OrchestratorReview(NullLogger.Instance, maxQuestionRounds: 2);
        var request = Request(autoApprove: false);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await review.RunAsync(Profile([orchestrator]), request, null, new Artifact("out", []), [Failed], [], CancellationToken.None);
        }

        Assert.Equal([false, false, true], orchestrator.AutoApproveSeen);
    }

    [Fact]
    public async Task RunAsync_NeedsHuman_IsReported()
    {
        var orchestrator = new ScriptedOrchestrator(null, [], needsHuman: true);
        var review = new OrchestratorReview(NullLogger.Instance, 3);

        var verdict = await review.RunAsync(Profile([orchestrator]), Request(autoApprove: true), null, new Artifact("out", []), [Failed], [], CancellationToken.None);

        Assert.True(verdict.NeedsHuman);
    }

    private static PipelineProfile Profile(IReadOnlyList<IAgent> agents)
    {
        return new PipelineProfile("test", agents, new LoopPolicy());
    }

    private static Host.Configuration.GenerateRequest Request(bool autoApprove)
    {
        return new Host.Configuration.GenerateRequest("hello", "trio", "out", null, null, null, 3, null, autoApprove);
    }

    private sealed class ScriptedOrchestrator(
        string? requirements,
        IReadOnlyList<string> assumptions,
        bool failed = false,
        bool needsHuman = false) : IAgent
    {
        public string Name => "orchestrator";

        public AgentRole Role => AgentRole.Orchestrator;

        public AgentContext? LastContext { get; private set; }

        public List<bool> AutoApproveSeen { get; } = [];

        public Task<AgentResult> RunAsync(AgentContext context, CancellationToken cancellationToken)
        {
            LastContext = context;
            AutoApproveSeen.Add(context.AutoApprove);
            return Task.FromResult(new AgentResult(
                assumptions,
                requirements,
                Tokens: new TokenCount(10, 5),
                Failed: failed,
                NeedsHuman: needsHuman));
        }
    }

    private sealed class NullLogger : Microsoft.Extensions.Logging.ILogger
    {
        public static NullLogger Instance { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => false;

        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
        }
    }
}
