using IacAgent.Core;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tools;

/// <summary>
/// The tools for one agent, one workspace, one iteration.
/// </summary>
/// <remarks>
/// <para>
/// <c>validate</c>, <c>scan_security</c> and <c>estimate_cost</c> run the host's own gates rather
/// than invoking Terraform or Checkov again. That is the point: a tool and a gate that could disagree
/// would be worse than no tool at all, because an agent would submit work a checker had just called
/// clean. Running the same <see cref="IGate"/> makes agreement structural instead of hoped for.
/// </para>
/// <para>
/// The gates keep their authority. A tool returns the same findings as text and decides nothing; the
/// host still runs every gate after the agent submits, and that run is what accepts the work.
/// </para>
/// </remarks>
internal sealed class AgentToolbox : IAgentTools
{
    private readonly IReadOnlyList<IGate> _gates;
    private readonly IProcessRunner _processRunner;
    private readonly string _workspace;
    private readonly ExistingConfiguration _existing;
    private readonly ToolPolicy _policy;
    private readonly ToolLedger _ledger;

    /// <summary>Creates a toolbox bound to one workspace.</summary>
    public AgentToolbox(
        IReadOnlyList<IGate> gates,
        IProcessRunner processRunner,
        string workspace,
        ExistingConfiguration existing,
        ToolPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(policy);
        _gates = gates;
        _processRunner = processRunner;
        _workspace = workspace;
        _existing = existing;
        _policy = policy;
        _ledger = new ToolLedger(policy, Fingerprint);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, int> Calls => _ledger.Calls;

    /// <inheritdoc />
    public long ElapsedMs => _ledger.ElapsedMs;

    /// <inheritdoc />
    public IReadOnlyList<string> Available => _policy.Limits.Select(limit => limit.Tool).ToList();

    /// <inheritdoc />
    public ToolPolicy Policy => _policy;

    /// <inheritdoc />
    public Task<ToolResult> ValidateAsync(CancellationToken cancellationToken)
    {
        return _ledger.RunAsync(
            ToolPolicy.Names.Validate,
            string.Empty,
            token => GateTextAsync(KnownGates.Validate, "The configuration is valid.", token),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ToolResult> ScanSecurityAsync(CancellationToken cancellationToken)
    {
        return _ledger.RunAsync(
            ToolPolicy.Names.ScanSecurity,
            string.Empty,
            token => GateTextAsync(KnownGates.Checkov, "No misconfiguration was reported.", token),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ToolResult> EstimateCostAsync(CancellationToken cancellationToken)
    {
        return _ledger.RunAsync(
            ToolPolicy.Names.EstimateCost,
            string.Empty,
            token => GateTextAsync(KnownGates.Infracost, "No priced resources were found.", token),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ToolResult> ResourceSchemaAsync(string resourceType, string? attribute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resourceType);
        return _ledger.RunAsync(
            ToolPolicy.Names.ResourceSchema,
            resourceType + " " + attribute,
            token => SchemaAnswerAsync(resourceType, attribute, token),
            cancellationToken);
    }

    /// <summary>
    /// Looks the argument up against the provider version this configuration actually pins, read from
    /// the draft on disk. Before anything is written there is no pin to read, and the lookup falls
    /// back to the provider default — which is the right answer to a question asked that early.
    /// </summary>
    private async Task<string> SchemaAnswerAsync(string resourceType, string? attribute, CancellationToken cancellationToken)
    {
        var index = await ProviderSchema.LoadAsync(_processRunner, PinnedProvider(), cancellationToken).ConfigureAwait(false);
        return index is null
            ? "The provider schema could not be read on this machine, so this cannot be checked. Write what the documentation says and let the gates check it."
            : index.Describe(resourceType, attribute);
    }

    private string? PinnedProvider()
    {
        return ConfigurationReader.Read(_workspace)?.AwsProviderVersion;
    }

    /// <inheritdoc />
    public Task<ToolResult> ReadProjectFileAsync(string relativePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        return _ledger.RunAsync(
            ToolPolicy.Names.ReadProjectFile,
            relativePath,
            _ => Task.FromResult(ReadExisting(relativePath)),
            cancellationToken);
    }

    /// <summary>
    /// Reads a file the run did not create. Restricted to the frozen snapshot's own list, so the
    /// model cannot name a path of its own: it may ask about this project's files and nothing else.
    /// Its own draft is already in its context, so there is nothing here it needs that it lacks.
    /// </summary>
    private string ReadExisting(string relativePath)
    {
        var match = _existing.Files.FirstOrDefault(file => string.Equals(file, relativePath, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            var known = _existing.Files.Count == 0 ? "none" : string.Join(", ", _existing.Files);
            return $"There is no such file in this project. Files that existed before this run: {known}.";
        }

        try
        {
            return File.ReadAllText(Path.Combine(_workspace, match));
        }
        catch (IOException exception)
        {
            return $"That file could not be read: {exception.Message}";
        }
    }

    private async Task<string> GateTextAsync(string gateName, string clean, CancellationToken cancellationToken)
    {
        var gate = _gates.FirstOrDefault(candidate => string.Equals(candidate.Name, gateName, StringComparison.Ordinal));
        if (gate is null)
        {
            return $"The {gateName} checker is not installed on this machine.";
        }

        var files = Directory.Exists(_workspace)
            ? Directory.EnumerateFiles(_workspace, "*.tf", SearchOption.TopDirectoryOnly)
                .Select(path => new GeneratedFile(Path.GetFileName(path), string.Empty))
                .ToList()
            : [];
        var result = await gate.CheckAsync(new Artifact(_workspace, files), cancellationToken).ConfigureAwait(false);
        if (result.Issues.Count == 0)
        {
            return clean;
        }

        var lines = result.Issues.Select(issue =>
            $"{issue.File}:{issue.Line} [{issue.Severity}] {issue.RuleId}: {issue.Message}");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// What "nothing has changed" means. Hashes the Terraform on disk, so an identical question about
    /// identical files is recognised as unanswerable a second time.
    /// </summary>
    private string Fingerprint()
    {
        if (!Directory.Exists(_workspace))
        {
            return string.Empty;
        }

        var names = Directory.EnumerateFiles(_workspace, "*.tf", SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetFileName(path))
            .OfType<string>()
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return ConfigurationHash.Of(_workspace, names);
    }
}
