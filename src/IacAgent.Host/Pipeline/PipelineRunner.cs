using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Doctor;
using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;

using Microsoft.Extensions.Logging;


namespace IacAgent.Host.Pipeline;

/// <summary>Runs a profile, the host gates, and the repair loop, then writes run.json.</summary>
public sealed class PipelineRunner
{
    private readonly ProfileCatalog _catalog;
    private readonly IReadOnlyList<IGate> _gates;
    private readonly IServiceProvider _services;
    private readonly ILogger<PipelineRunner> _logger;
    private readonly IModelRouter _router;
    private readonly IReadOnlyList<IRedactionRule> _rules;
    private readonly IProcessRunner _processRunner;
    private readonly IUserInteraction _interaction;

    /// <summary>Creates a runner from the registered profiles and gates.</summary>
    public PipelineRunner(
        ProfileCatalog catalog,
        IEnumerable<IGate> gates,
        IServiceProvider services,
        ILogger<PipelineRunner> logger,
        IModelRouter router,
        IEnumerable<IRedactionRule> rules,
        IProcessRunner processRunner,
        IUserInteraction interaction)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(interaction);
        _catalog = catalog;
        _gates = gates.OrderBy(gate => gate.Order).ToList();
        _services = services;
        _logger = logger;
        _router = router;
        _rules = rules.ToList();
        _processRunner = processRunner;
        _interaction = interaction;
    }

    /// <summary>Runs one generate request.</summary>
    public async Task<PipelineResult> RunAsync(GenerateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var outputDirectory = Path.GetFullPath(request.OutputDirectory);
        var recorder = new RunRecorder(request, _rules, _router.GetModelId(ModelTier.Strong), _router.GetModelId(ModelTier.Cheap), request.Security);
        var workspace = RunWorkspace.Create(recorder.RunId);
        Exception? thrown = null;
        try
        {
            try
            {
                return await ExecuteAsync(request, workspace, outputDirectory, recorder, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                thrown = exception;
                await WriteFailureAsync(workspace, recorder, exception, cancellationToken).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            PublishWorkspace(workspace, outputDirectory, request.Verbose, thrown);
        }
    }

    private async Task<PipelineResult> ExecuteAsync(
        GenerateRequest request,
        string workspace,
        string outputDirectory,
        RunRecorder recorder,
        CancellationToken cancellationToken)
    {
        var profile = _catalog.Create(request.Profile, _services);
        if (profile is null)
        {
            _logger.LogWarning("Profile {Profile} is not registered.", request.Profile);
            await recorder.WriteAsync(workspace, RunOutcome.ConfigError, cancellationToken).ConfigureAwait(false);
            return new PipelineResult(RunOutcome.ConfigError, outputDirectory);
        }

        await RecordToolVersionsAsync(recorder, cancellationToken).ConfigureAwait(false);
        var store = ContextStore.For(outputDirectory, _rules);
        var assumptions = new List<string>();
        string? understood = null;
        var existing = ExistingSnapshot.Take(outputDirectory, workspace, request.Prompt, request.NamedAddresses);
        if (!existing.IsEmpty && !await AgreedAsync(request, existing, assumptions, cancellationToken).ConfigureAwait(false))
        {
            recorder.SetExisting(existing, 0);
            recorder.AddAssumptions(assumptions);
            await recorder.WriteAsync(workspace, RunOutcome.Cancelled, cancellationToken).ConfigureAwait(false);
            return new PipelineResult(RunOutcome.Cancelled, outputDirectory);
        }

        try
        {
            return await StagesAsync(request with { Existing = existing }, profile, workspace, outputDirectory, recorder, assumptions, result => understood = result, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await WriteContextAsync(store, recorder.RunId, understood, assumptions).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tells the user what is already in the directory and asks before adding to it.
    /// </summary>
    /// <remarks>
    /// The consent is informational; the protection is <see cref="OwnershipGuard"/>, which is
    /// host-enforced. That is why an unanswerable question proceeds rather than stops: with no
    /// terminal there is nobody to ask, the ownership rules still hold, and refusing would make the
    /// tool unusable from a script. An explicit refusal is honoured.
    /// </remarks>
    private async Task<bool> AgreedAsync(
        GenerateRequest request,
        ExistingConfiguration existing,
        List<string> assumptions,
        CancellationToken cancellationToken)
    {
        var summary = $"{Count(existing.Files.Count, "Terraform file")} and {Count(existing.Resources.Count, "declared address")}";
        _logger.LogInformation("This directory already holds {Summary}.", summary);
        assumptions.Add($"Extended an existing configuration: {summary}.");
        if (request.AutoApprove)
        {
            return true;
        }

        var named = existing.Named.Count == 0
            ? "Your request named none of them, so none will be changed."
            : $"Your request named {string.Join(", ", existing.Named)}, so only those may change.";
        var answer = await _interaction.AskAsync(
            $"This directory already holds {summary}. {named} Nothing else will be modified or removed. Continue? [Y/n]",
            cancellationToken).ConfigureAwait(false);
        if (answer is null)
        {
            assumptions.Add("Nobody was available to confirm extending the existing configuration, so the run continued under the ownership rules.");
            return true;
        }

        var declined = answer.Trim().StartsWith('n') || answer.Trim().StartsWith('N');
        if (declined)
        {
            assumptions.Add("The user declined to extend the existing configuration.");
        }

        return !declined;
    }

    private static string Count(int value, string noun)
    {
        var plural = value == 1 ? noun : noun + "s";
        return $"{value.ToString(System.Globalization.CultureInfo.InvariantCulture)} {plural}";
    }

    private async Task WriteContextAsync(ContextStore store, string runId, string? requirements, IReadOnlyList<string> assumptions)
    {
        try
        {
            await store.WriteAsync(runId, requirements, assumptions, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Could not write {Directory}.", store.Root);
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Could not write {Directory}.", store.Root);
        }
    }

    private async Task<PipelineResult> StagesAsync(
        GenerateRequest request,
        PipelineProfile profile,
        string workspace,
        string outputDirectory,
        RunRecorder recorder,
        List<string> assumptions,
        Action<string?> understood,
        CancellationToken cancellationToken)
    {
        var loop = EffectiveLoop(request, profile);
        var provider = string.IsNullOrWhiteSpace(request.Endpoint) ? "openrouter" : "local";
        _logger.LogInformation(
            "Running profile {Profile}. Provider {Provider}. Repair limit {MaxRepairIterations}.",
            profile.Name,
            provider,
            loop.MaxRepairIterations);

        var stage = new OpeningStage(_logger);
        var opening = await stage.RunOrchestratorsAsync(profile, request, assumptions, cancellationToken).ConfigureAwait(false);
        understood(opening.Requirements);
        if (opening.Kind == OpeningKind.NeedsHuman)
        {
            recorder.RecordIteration(new IterationRecord(1, [], opening.Tokens));
            recorder.AddAssumptions(assumptions);
            await recorder.WriteAsync(workspace, RunOutcome.NeedsHuman, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Run finished with {Outcome}.", RunOutcome.NeedsHuman);
            return new PipelineResult(RunOutcome.NeedsHuman, outputDirectory);
        }

        if (opening.Kind == OpeningKind.Failed)
        {
            return await StopOpeningAsync(workspace, outputDirectory, assumptions, recorder, opening, cancellationToken).ConfigureAwait(false);
        }

        var advised = await stage.RunAdvisorsAsync(profile, request, opening.Requirements, assumptions, opening.Tokens, cancellationToken).ConfigureAwait(false);
        var repair = await new RepairLoop(_gates, _logger, _rules, _processRunner).RunAsync(
            profile,
            request,
            workspace,
            advised.Requirements,
            advised.DesignNotes,
            assumptions,
            recorder,
            advised.Tokens,
            loop,
            cancellationToken).ConfigureAwait(false);
        recorder.AddAssumptions(assumptions);
        recorder.SetFiles(repair.Files.Select(file => file.RelativePath));
        recorder.SetResources(TerraformResourceInventory.Count(repair.Files));
        recorder.SetExisting(request.Existing, repair.NotOurs);
        await recorder.WriteAsync(workspace, repair.Outcome, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Run finished with {Outcome}.", repair.Outcome);
        return new PipelineResult(repair.Outcome, outputDirectory);
    }

    private async Task RecordToolVersionsAsync(RunRecorder recorder, CancellationToken cancellationToken)
    {
        var terraform = await ToolVersionReader.ReadAsync(_processRunner, "terraform", ["version"], cancellationToken).ConfigureAwait(false);
        var checkov = await ToolVersionReader.ReadAsync(_processRunner, "checkov", ["--version"], cancellationToken).ConfigureAwait(false);
        recorder.SetTools(terraform.Ok ? terraform.Detail : string.Empty, checkov.Ok ? checkov.Detail : string.Empty);
    }

    private async Task WriteFailureAsync(
        string outputDirectory,
        RunRecorder recorder,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var cancelled = exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
        if (!cancelled)
        {
            _logger.LogError(exception, "Run failed.");
        }

        recorder.SetError(FirstLine(exception));
        try
        {
            await recorder.WriteAsync(outputDirectory, cancelled ? RunOutcome.Cancelled : RunOutcome.Error, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception writeException)
        {
            _logger.LogError(writeException, "Could not write run.json after the run failed.");
        }
    }

    private static string FirstLine(Exception exception)
    {
        var message = exception.Message;
        var end = message.IndexOfAny(['\r', '\n']);
        var line = end < 0 ? message : message[..end];
        return string.IsNullOrWhiteSpace(line) ? exception.GetType().Name : line.Trim();
    }

    private static LoopPolicy EffectiveLoop(GenerateRequest request, PipelineProfile profile)
    {
        return new LoopPolicy(
            request.MaxRepairIterations ?? profile.Loop.MaxRepairIterations,
            request.MaxTotalTokens ?? profile.Loop.MaxTotalTokens);
    }

    private async Task<PipelineResult> StopOpeningAsync(
        string workspace,
        string outputDirectory,
        List<string> assumptions,
        RunRecorder recorder,
        Opening opening,
        CancellationToken cancellationToken)
    {
        var message = opening.FailureMessage ?? "The orchestrator failed.";
        var results = new GateResult[]
        {
            new(KnownGates.Orchestrator, false, [new GateIssue(string.Empty, null, KnownGates.Orchestrator, "error", message)]),
        };
        recorder.RecordIteration(new IterationRecord(1, [new GateSummary(KnownGates.Orchestrator, false, 1, 1)], opening.Tokens));
        recorder.AddAssumptions(assumptions);
        await EscalationReport.WriteAsync(workspace, RunOutcome.GateFailed, results, [], _rules, cancellationToken).ConfigureAwait(false);
        await recorder.WriteAsync(workspace, RunOutcome.GateFailed, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Run finished with {Outcome}.", RunOutcome.GateFailed);
        return new PipelineResult(RunOutcome.GateFailed, outputDirectory);
    }

    private void PublishWorkspace(string workspace, string outputDirectory, bool verbose, Exception? thrown)
    {
        try
        {
            RunWorkspace.Publish(workspace, outputDirectory);
            if (verbose)
            {
                _logger.LogInformation("Workspace kept at {Workspace}.", workspace);
            }
            else
            {
                RunWorkspace.Delete(workspace);
            }
        }
        catch (Exception exception)
        {
            if (thrown is null)
            {
                throw;
            }

            _logger.LogError(exception, "Could not copy the workspace to {Output}.", outputDirectory);
        }
    }

    private static TokenCount Add(TokenCount current, TokenCount? addition)
    {
        return addition is null ? current : current.Plus(addition);
    }
}
