using System.Globalization;
using System.Text.Json;

using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Terraform;

using Microsoft.Extensions.Logging;

namespace IacAgent.Host.Analyse;

/// <summary>
/// Reads an existing configuration, runs the checkers over it, and asks the advisory agents what it
/// means. Writes no Terraform.
/// </summary>
/// <remarks>
/// The read-only guarantee is structural, not a rule this class follows: the profile it runs has no
/// <see cref="AgentRole.Developer"/>, so there is nothing in it that could write even if asked. This
/// class never touches the repair loop.
/// </remarks>
public sealed class AnalyseCommand(
    ProfileCatalog catalog,
    IEnumerable<IGate> gates,
    IServiceProvider services,
    IEnumerable<IRedactionRule> rules,
    ILogger<AnalyseCommand> logger)
{
    private readonly IReadOnlyList<IGate> _gates = gates.OrderBy(gate => gate.Order).ToList();
    private readonly IReadOnlyList<IRedactionRule> _rules = rules.ToList();

    /// <summary>Analyses the configuration in <paramref name="directory"/>.</summary>
    /// <param name="directory">The directory to read.</param>
    /// <param name="question">What the user wants to know, or empty for a general report.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    public async Task<AnalyseReport> RunAsync(string directory, string question, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(question);
        var root = Path.GetFullPath(directory);
        var project = ConfigurationReader.Read(root);
        if (project is null)
        {
            return AnalyseReport.Empty(root);
        }

        var workspace = RunWorkspace.Create("analyse-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            WorkspaceFiles.Seed(workspace, root, project.Files);
            var results = await CheckAsync(workspace, project.Files, cancellationToken).ConfigureAwait(false);
            var findings = FindingList.From(results);
            await WriteFindingsAsync(root, project, findings, cancellationToken).ConfigureAwait(false);
            var notes = await AskAsync(project, results, question, cancellationToken).ConfigureAwait(false);
            return new AnalyseReport(root, Summarise(project), findings, notes.Notes, notes.Tokens, notes.Unavailable);
        }
        finally
        {
            RunWorkspace.Delete(workspace);
        }
    }

    /// <summary>
    /// Runs the gates for what they report, not for what they decide. Nothing here accepts or
    /// rejects anything: there is no artifact to accept.
    /// </summary>
    private async Task<IReadOnlyList<GateResult>> CheckAsync(
        string workspace,
        IReadOnlyList<string> files,
        CancellationToken cancellationToken)
    {
        var artifact = new Artifact(workspace, files.Select(file => new GeneratedFile(file, string.Empty)).ToList());
        var results = new List<GateResult>();
        foreach (var gate in _gates)
        {
            try
            {
                results.Add(await gate.CheckAsync(artifact, cancellationToken).ConfigureAwait(false));
            }
            catch (InvalidOperationException exception)
            {
                logger.LogWarning("The {Gate} checker could not run: {Reason}", gate.Name, exception.Message);
            }
        }

        return results;
    }

    /// <summary>Asks the advisors what the configuration and its findings mean.</summary>
    private async Task<(IReadOnlyList<AnalyseNote> Notes, TokenCount Tokens, string? Unavailable)> AskAsync(
        TerraformProject project,
        IReadOnlyList<GateResult> results,
        string question,
        CancellationToken cancellationToken)
    {
        var profile = catalog.Create("analyse", services);
        if (profile is null)
        {
            logger.LogWarning("The analyse profile is not registered, so only the checkers ran.");
            return ([], new TokenCount(0, 0), "The analyse profile is not registered.");
        }

        var advisory = results.SelectMany(result => result.Issues).ToList();
        var inventory = Inventory(project);
        var asked = string.IsNullOrWhiteSpace(question) ? DefaultQuestion : question;

        var notes = new List<AnalyseNote>();
        var tokens = new TokenCount(0, 0);
        var redactor = new Redaction.Redactor(_rules);
        foreach (var agent in profile.Agents)
        {
            logger.LogInformation("Running agent {Agent}.", agent.Name);
            var context = new AgentContext(
                asked,
                AutoApprove: true,
                RequirementsJson: inventory,
                GateResults: results,
                Brief: Brief(agent.Name),
                Advisory: advisory);
            try
            {
                var result = await agent.RunAsync(context, cancellationToken).ConfigureAwait(false);
                tokens = result.Tokens is null ? tokens : tokens.Plus(result.Tokens);
                if (!string.IsNullOrWhiteSpace(result.Review))
                {
                    notes.Add(new AnalyseNote(agent.Name, redactor.Redact(result.Review.Trim())));
                }
            }
            catch (InvalidOperationException exception)
            {
                // No model configured, or none reachable. The checkers already ran and what they
                // found is worth having on its own, so the analysis continues without commentary
                // rather than throwing away a result the user can act on.
                logger.LogWarning("{Agent} could not run: {Reason}", agent.Name, exception.Message);
                return (notes, tokens, redactor.Redact(exception.Message));
            }
        }

        return (notes, tokens, null);
    }

    private const string DefaultQuestion =
        "Describe this AWS infrastructure: what it is for, what stands out as a risk, and what it costs to run.";

    /// <summary>
    /// What this particular agent is being asked, as distinct from what the user asked.
    /// </summary>
    /// <remarks>
    /// Without this the three advisors all answered the same broad question and produced near
    /// duplicates — observed on a real run, where the architect volunteered per-GB S3 prices and the
    /// FinOps agent volunteered missing dead-letter queues. Their own prompts are written for
    /// generation, where the pipeline position implies the job; in analysis nothing implies it, so it
    /// has to be said. Three answers to three questions are worth reading; three answers to one are
    /// worth a third of the tokens they cost.
    /// </remarks>
    private static string Brief(string agent)
    {
        return agent switch
        {
            "architect" =>
                "Answer only about shape. What is this infrastructure for, how do the pieces fit together, and what is "
                + "structurally missing or in the wrong place? Say nothing about price and nothing about individual findings.",
            "finops-explainer" =>
                "Answer only about money. Which of these resources are charged for, which are free until used, and what "
                + "would move the bill most? Name the resources. Say nothing about security.",
            "security-reviewer" =>
                "Answer only about the findings you were given. Which of them matter here and which do not, and why? "
                + "Prefer an attribute fix over a new resource, and say plainly when a finding does not apply to this design. "
                + "Start with the findings. Do not describe what the infrastructure is; another agent has already done that.",
            _ => string.Empty,
        };
    }

    /// <summary>The configuration as the agents see it. The same shape the orchestrator produces.</summary>
    private static string Inventory(TerraformProject project)
    {
        var document = new InventoryDocument(
            $"An existing AWS configuration of {project.ResourceCount} declared resources.",
            "unknown",
            project.ResourceAddresses,
            project.DataSources,
            project.Variables,
            project.Outputs,
            project.AwsProviderVersion,
            project.Backend);
        return JsonSerializer.Serialize(document, AnalyseJsonContext.Default.InventoryDocument);
    }

    private async Task WriteFindingsAsync(
        string root,
        TerraformProject project,
        IReadOnlyList<FindingDocument> findings,
        CancellationToken cancellationToken)
    {
        var document = new FindingsDocument
        {
            AnalysedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            Hash = ConfigurationHash.Of(project.Directory, project.Files),
            Findings = findings,
        };
        try
        {
            var context = Path.Combine(root, ".iacagent", "context");
            Directory.CreateDirectory(context);
            await File.WriteAllTextAsync(
                Path.Combine(context, "findings.json"),
                JsonSerializer.Serialize(document, FindingsJson.TypeInfo),
                cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Could not write findings.json.");
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogWarning(exception, "Could not write findings.json.");
        }
    }

    private static AnalyseSubject Summarise(TerraformProject project)
    {
        return new AnalyseSubject(
            project.Files.Count,
            project.ResourceBlockCount,
            project.ResourceTypes,
            project.Modules.Count,
            project.AwsProviderVersion,
            project.Backend);
    }
}
