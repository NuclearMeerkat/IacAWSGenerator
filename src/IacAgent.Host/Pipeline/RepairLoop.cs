using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Configuration;
using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;
using IacAgent.Host.Tools;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Pipeline;

/// <summary>Asks the developer for files, runs the gates, and stops on the loop rules.</summary>
internal sealed class RepairLoop(
    IReadOnlyList<IGate> gates,
    ILogger logger,
    IReadOnlyList<IRedactionRule> rules,
    IProcessRunner processRunner)
{
    /// <summary>
    /// How many times one run may take a decision to the user mid-loop. Matches the opening
    /// dialogue's own limit: by the third interruption the person has stopped watching.
    /// </summary>
    private const int MaxReviewQuestionRounds = 3;

    public async Task<RepairResult> RunAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string outputDirectory,
        string? requirements,
        string? designNotes,
        List<string> assumptions,
        RunRecorder recorder,
        TokenCount openingTokens,
        LoopPolicy loop,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? briefs = null)
    {
        var developers = profile.Agents.Where(agent => agent.Role == AgentRole.Developer).ToList();
        var state = new RepairState([], [], null, 0, openingTokens, [], []);
        var review = new OrchestratorReview(logger, MaxReviewQuestionRounds);
        var newAssumptions = false;
        while (true)
        {
            var reviewTokens = new TokenCount(0, 0);
            if (OrchestratorReview.Warranted(state.Repairs, state.LastResults, newAssumptions, revisionAsked: false))
            {
                var reviewed = await review.RunAsync(
                    profile,
                    request,
                    requirements,
                    new Artifact(outputDirectory, state.Files),
                    state.LastResults,
                    assumptions,
                    cancellationToken).ConfigureAwait(false);
                requirements = reviewed.Requirements;
                reviewTokens = reviewed.Tokens;
                // In auto mode the orchestrator has already been told the decision is its own. If it
                // still will not take it, the developer has attempts left and nobody can answer, so
                // the run goes on with the plan as it stands and says so. Interactive runs stop.
                if (reviewed.NeedsHuman && request.AutoApprove)
                {
                    logger.LogWarning("The review asked for a person in auto mode; continuing with the current plan.");
                    assumptions.Add(UndecidedInAutoMode);
                }
                else if (reviewed.NeedsHuman)
                {
                    await EscalationReport.WriteAsync(outputDirectory, RunOutcome.NeedsHuman, state.LastResults, state.Files, rules, cancellationToken).ConfigureAwait(false);
                    return new RepairResult(RunOutcome.NeedsHuman, state.Files, state.SetAside.Count);
                }
            }

            // A toolbox per iteration, not per run: the call ceilings and the repeat suppression are
            // both meant to reset once the agent has actually changed something.
            var tools = Toolbox(developers.FirstOrDefault(), request, outputDirectory, requirements);
            var before = assumptions.Count;
            var turn = await AskDeveloperAsync(developers, request, outputDirectory, requirements, designNotes, assumptions, state, tools, BriefFor(briefs, "developer"), cancellationToken).ConfigureAwait(false);
            newAssumptions = assumptions.Count > before;
            state = await WriteAndCheckAsync(outputDirectory, state, turn, request.Existing, requirements, cancellationToken).ConfigureAwait(false);
            RecordIteration(recorder, state, Add(turn.IterationTokens, reviewTokens), openingTokens, tools);
            var next = request.Ungated ? NextStep.Succeed : DecideNext(state, loop);
            if (next == NextStep.Succeed)
            {
                var kept = await AcceptAsync(profile, request, outputDirectory, requirements, state, assumptions, briefs, developers, recorder, cancellationToken).ConfigureAwait(false);
                var outcome = request.Ungated ? RunOutcome.Emitted : RunOutcome.Succeeded;
                return new RepairResult(outcome, kept.Files, kept.SetAside.Count);
            }

            if (next == NextStep.Stop)
            {
                var outcome = await StopAsync(outputDirectory, state, cancellationToken).ConfigureAwait(false);
                return new RepairResult(outcome, state.Files, state.SetAside.Count);
            }

            state = state with { PreviousSignature = IssueSignature.Create(state.LastResults), Repairs = state.Repairs + 1 };
        }
    }

    /// <summary>
    /// The developer's tools for one iteration, or null when the run has them off. Null rather than an
    /// empty toolbox: nothing is attached to the request and nothing is said about tools in the
    /// prompt, so the arm is identical to the behaviour before tools existed.
    /// </summary>
    private IAgentTools? Toolbox(IAgent? agent, GenerateRequest request, string outputDirectory, string? requirements)
    {
        return agent is null ? null : RoleTools.Create(agent, request, outputDirectory, gates, processRunner, UsageLoad.FromRequirements(requirements));
    }

    private static string? BriefFor(IReadOnlyDictionary<string, string>? briefs, string agent)
    {
        return briefs is not null && briefs.TryGetValue(agent, out var brief) ? brief : null;
    }

    private async Task<DeveloperTurn> AskDeveloperAsync(
        IReadOnlyList<IAgent> developers,
        GenerateRequest request,
        string outputDirectory,
        string? requirements,
        string? designNotes,
        List<string> assumptions,
        RepairState state,
        IAgentTools? tools,
        string? brief,
        CancellationToken cancellationToken)
    {
        var context = RepairContext.ForDeveloper(
            request,
            outputDirectory,
            requirements,
            designNotes,
            state.Files,
            state.LastResults,
            state.Repairs,
            tools,
            brief);
        var iteration = new TokenCount(0, 0);
        var tokens = state.Tokens;
        var files = state.Files;
        var failedWithoutFiles = false;
        string? failureMessage = null;
        foreach (var developer in developers)
        {
            logger.LogInformation("Running agent {Agent}.", developer.Name);
            var result = await developer.RunAsync(context, cancellationToken).ConfigureAwait(false);
            assumptions.AddRange(result.Assumptions);
            iteration = Add(iteration, result.Tokens);
            tokens = Add(tokens, result.Tokens);
            if (result.Files is not null)
            {
                files = state.Repairs == 0 ? result.Files.ToList() : WorkspaceFiles.Merge(files, result.Files);
            }

            failedWithoutFiles = result.Failed && result.Files is null;
            failureMessage = result.FailureMessage;
        }

        return new DeveloperTurn(files, iteration, tokens, failedWithoutFiles, failureMessage);
    }

    private async Task<RepairState> WriteAndCheckAsync(
        string outputDirectory,
        RepairState state,
        DeveloperTurn turn,
        ExistingConfiguration existing,
        string? requirements,
        CancellationToken cancellationToken)
    {
        if (turn.FailedWithoutFiles && state.Repairs > 0)
        {
            var failure = DeveloperFailure(turn.FailureMessage);
            var kept = state.LastResults.Where(result => result.GateName != KnownGates.Developer).Append(failure).ToList();
            return state with { Files = turn.Files, LastResults = kept, IterationResults = [failure], Tokens = turn.TotalTokens, GateDurations = [] };
        }

        if (turn.FailedWithoutFiles)
        {
            var failure = DeveloperFailure(turn.FailureMessage);
            return state with { Files = turn.Files, LastResults = [failure], IterationResults = [failure], Tokens = turn.TotalTokens, GateDurations = [] };
        }

        var (writable, refused) = OwnershipGuard.Filter(turn.Files, existing, outputDirectory);
        if (writable.Count > 0)
        {
            WorkspaceFiles.ReplaceTerraformFiles(outputDirectory, writable, existing.Files);
        }

        WriteUsage(outputDirectory, requirements);
        var measured = await new GateRunner(gates, logger).RunAsync(new Artifact(outputDirectory, writable), cancellationToken).ConfigureAwait(false);
        var files = WorkspaceFiles.Read(outputDirectory, writable);
        var scoped = OwnershipGuard.Rescope(measured.Select(pass => pass.Result).ToList(), existing);

        // After the gates, because a plan needs the providers that validate's init downloads.
        var plan = await PlanCheck.RunAsync(processRunner, outputDirectory, cancellationToken).ConfigureAwait(false);
        var results = OwnershipGuard.WithOwnershipFailures(scoped.Results, existing, outputDirectory, refused, plan);
        if (scoped.SetAside.Count > 0)
        {
            logger.LogInformation(
                "{Count} findings are in files this run did not create. Reported, not repaired.",
                scoped.SetAside.Count);
        }

        return state with
        {
            Files = files,
            LastResults = results,
            IterationResults = results,
            Tokens = turn.TotalTokens,
            GateDurations = measured.Select(pass => pass.DurationMs).ToList(),
            SetAside = scoped.SetAside,
        };
    }

    /// <summary>Recorded when a review in auto mode still asked for a person after being told to decide.</summary>
    internal const string UndecidedInAutoMode =
        "The review asked for a person after being told to decide, and nobody can answer in auto mode, so the run continued with the plan as it stood.";

    private static void RecordIteration(
        RunRecorder recorder,
        RepairState state,
        TokenCount iterationTokens,
        TokenCount openingTokens,
        IAgentTools? tools)
    {
        var tokens = state.Repairs == 0 ? Add(openingTokens, iterationTokens) : iterationTokens;
        var gates = state.IterationResults.Select((result, index) => new GateSummary(
            result.GateName,
            result.Passed,
            result.Issues.Count,
            result.Issues.Count(issue => issue.IsBlocking),
            index < state.GateDurations.Count ? state.GateDurations[index] : 0)).ToList();
        var failure = state.IterationResults
            .Where(result => result.GateName == KnownGates.Developer)
            .SelectMany(result => result.Issues)
            .Select(issue => issue.Message)
            .FirstOrDefault();
        recorder.RecordIteration(new IterationRecord(
            state.Repairs + 1,
            gates,
            tokens,
            tools?.Calls,
            tools?.ElapsedMs ?? 0,
            tools?.Log.ToList(),
            failure,
            state.IterationResults));
    }

    /// <summary>
    /// Whether to stop, repair, or accept. An ungated run never reaches this: it takes the first
    /// artifact, because the arm exists to measure one attempt rather than a loop.
    /// </summary>
    private static NextStep DecideNext(RepairState state, LoopPolicy loop)
    {
        if (state.LastResults.All(result => result.Passed))
        {
            return NextStep.Succeed;
        }

        if (OverTokenLimit(loop, state.Tokens))
        {
            return NextStep.Stop;
        }

        var signature = IssueSignature.Create(state.LastResults);
        if (state.PreviousSignature is not null && signature == state.PreviousSignature)
        {
            return NextStep.Stop;
        }

        return state.Repairs >= loop.MaxRepairIterations ? NextStep.Stop : NextStep.Continue;
    }

    private async Task<RunOutcome> StopAsync(string outputDirectory, RepairState state, CancellationToken cancellationToken)
    {
        var outcome = FailureOutcome(state.LastResults);
        await EscalationReport.WriteAsync(outputDirectory, outcome, state.LastResults, state.Files, rules, cancellationToken).ConfigureAwait(false);
        return outcome;
    }

    /// <summary>
    /// Reviewers see a passing attempt. One of them may ask for a single revision. If that revision
    /// fails a gate, the files from the passing attempt are put back.
    /// </summary>
    private async Task<RepairState> AcceptAsync(
        PipelineProfile profile,
        GenerateRequest request,
        string outputDirectory,
        string? requirements,
        RepairState state,
        List<string> assumptions,
        IReadOnlyDictionary<string, string>? briefs,
        IReadOnlyList<IAgent> developers,
        RunRecorder recorder,
        CancellationToken cancellationToken)
    {
        var review = await new PostGateReview(logger, rules, processRunner, gates).RunAsync(
            profile,
            request,
            outputDirectory,
            requirements,
            state.Files,
            state.LastResults,
            briefs,
            cancellationToken).ConfigureAwait(false);
        recorder.Include(review.Tokens);
        if (!review.RequestsRevision || request.Ungated || developers.Count == 0)
        {
            return state with { Tokens = Add(state.Tokens, review.Tokens) };
        }

        logger.LogInformation("A reviewer asked for one revision.");
        var accepted = state;
        var revising = state with { Repairs = Math.Max(state.Repairs, 1) };
        var tools = Toolbox(developers[0], request, outputDirectory, requirements);
        var turn = await AskDeveloperAsync(developers, request, outputDirectory, requirements, review.Requests, assumptions, revising, tools, BriefFor(briefs, "developer"), cancellationToken).ConfigureAwait(false);
        var revised = await WriteAndCheckAsync(outputDirectory, revising, turn, request.Existing, requirements, cancellationToken).ConfigureAwait(false);
        if (revised.LastResults.All(result => result.Passed))
        {
            RecordIteration(recorder, revised with { Repairs = state.Repairs + 1 }, turn.IterationTokens, new TokenCount(0, 0), tools);
            return revised;
        }

        recorder.Include(turn.IterationTokens);

        logger.LogInformation("The revision failed a gate. Restoring the last files that passed.");
        WorkspaceFiles.ReplaceTerraformFiles(outputDirectory, accepted.Files, request.Existing.Files);
        return accepted with { Tokens = revised.Tokens };
    }

    private void WriteUsage(string directory, string? requirements)
    {
        if (!InfracostUsage.TryWrite(directory, UsageLoad.FromRequirements(requirements)))
        {
            logger.LogInformation("No monthly load figure: a usage-metered resource has no load-table row.");
        }
    }

    private static GateResult DeveloperFailure(string? failureMessage)
    {
        var message = failureMessage ?? "The developer returned no files.";
        return new GateResult(KnownGates.Developer, false, [new GateIssue(string.Empty, null, "developer-output", "error", message)]);
    }

    private static RunOutcome FailureOutcome(IReadOnlyList<GateResult> results)
    {
        var failed = results.Where(result => !result.Passed).SelectMany(result => result.Issues).ToList();
        if (failed.Count > 0 && failed.All(issue => issue.RuleId == KnownGateRules.BudgetExceeded))
        {
            return RunOutcome.BudgetExceeded;
        }

        return RunOutcome.GateFailed;
    }

    private static bool OverTokenLimit(LoopPolicy loop, TokenCount tokens)
    {
        return loop.MaxTotalTokens is not null && tokens.Input + tokens.Output > loop.MaxTotalTokens.Value;
    }

    private static TokenCount Add(TokenCount current, TokenCount? addition)
    {
        return addition is null ? current : current.Plus(addition);
    }

    private sealed record RepairState(
        IReadOnlyList<GeneratedFile> Files,
        IReadOnlyList<GateResult> LastResults,
        string? PreviousSignature,
        int Repairs,
        TokenCount Tokens,
        IReadOnlyList<long> GateDurations,
        IReadOnlyList<GateResult> IterationResults)
    {
        /// <summary>Findings in files the run did not create. Reported, never repaired.</summary>
        public IReadOnlyList<GateIssue> SetAside { get; init; } = [];
    }

    private sealed record DeveloperTurn(
        IReadOnlyList<GeneratedFile> Files,
        TokenCount IterationTokens,
        TokenCount TotalTokens,
        bool FailedWithoutFiles,
        string? FailureMessage);

    /// <summary>
    /// How the loop ended, and how many findings were left to the directory's owner.
    /// </summary>
    internal sealed record RepairResult(RunOutcome Outcome, IReadOnlyList<GeneratedFile> Files, int NotOurs = 0);

    private enum NextStep
    {
        Continue,
        Succeed,
        Stop,
    }
}
