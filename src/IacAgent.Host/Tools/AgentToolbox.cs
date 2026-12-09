using System.Security.Cryptography;
using System.Text;

using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tools;

/// <summary>
/// The tools for one agent, one workspace, one iteration.
/// </summary>
/// <remarks>
/// A tool exists only to give an agent something its input does not already contain: a preview of a
/// verdict nobody has given yet (<c>check</c>), or data it cannot otherwise see (<c>resource_schema</c>,
/// <c>read_project_file</c>). Nothing here re-runs a check whose result an agent was already handed,
/// which is why reviewers, who run after the gates and receive their findings, get no checker. The
/// gates keep their authority: a tool answers, the host still runs every gate after the agent submits.
/// </remarks>
internal sealed class AgentToolbox : IAgentTools
{
    private readonly DraftCheck _check;
    private readonly IProcessRunner _processRunner;
    private readonly string _workspace;
    private readonly ExistingConfiguration _existing;
    private readonly ToolPolicy _policy;
    private readonly ToolLedger _ledger;
    private readonly List<ToolCallRecord> _log = [];

    /// <summary>Creates a toolbox bound to one workspace.</summary>
    public AgentToolbox(
        IReadOnlyList<IGate> gates,
        IProcessRunner processRunner,
        string workspace,
        ExistingConfiguration existing,
        ToolPolicy policy,
        UsageLoad load)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(load);
        _check = new DraftCheck(gates, workspace, existing, load);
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
    public IReadOnlyList<ToolCallRecord> Log => _log;

    /// <inheritdoc />
    public IReadOnlyList<string> Available => _policy.Limits.Select(limit => limit.Tool).ToList();

    /// <inheritdoc />
    public ToolPolicy Policy => _policy;

    /// <inheritdoc />
    public Task<ToolResult> CheckAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return LoggedAsync(
            ToolPolicy.Names.Check,
            DraftSummary(draft),
            _ledger.RunAsync(ToolPolicy.Names.Check, DraftKey(draft), token => _check.RunAsync(draft, token), cancellationToken));
    }

    /// <inheritdoc />
    public Task<ToolResult> ResourceSchemaAsync(string resourceType, string? attribute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resourceType);
        var question = (resourceType + " " + attribute).Trim();
        return LoggedAsync(
            ToolPolicy.Names.ResourceSchema,
            question,
            _ledger.RunAsync(ToolPolicy.Names.ResourceSchema, question, token => SchemaAnswerAsync(resourceType, attribute, token), cancellationToken));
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
        return LoggedAsync(
            ToolPolicy.Names.ReadProjectFile,
            relativePath,
            _ledger.RunAsync(ToolPolicy.Names.ReadProjectFile, relativePath, _ => Task.FromResult(ReadExisting(relativePath)), cancellationToken));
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

    /// <summary>The longest part of an answer kept in the log: enough for the first few issues.</summary>
    private const int AnswerExcerpt = 600;

    private async Task<ToolResult> LoggedAsync(string tool, string input, Task<ToolResult> call)
    {
        var result = await call.ConfigureAwait(false);
        var answer = result.Text.Length <= AnswerExcerpt ? result.Text : result.Text[..AnswerExcerpt] + "…";
        _log.Add(new ToolCallRecord(tool, input, answer, result.Ran));
        return result;
    }

    /// <summary>File names and sizes, never content: the log says what was passed, the draft itself is in the reply.</summary>
    private static string DraftSummary(IReadOnlyList<GeneratedFile> draft)
    {
        return draft.Count == 0
            ? "(no files)"
            : string.Join(", ", draft.Select(file => $"{file.RelativePath} ({file.Content.Length} chars)"));
    }

    /// <summary>
    /// The draft's identity for repeat suppression. The workspace does not change while the agent
    /// drafts, so the workspace fingerprint alone would call a changed draft "unchanged".
    /// </summary>
    private static string DraftKey(IReadOnlyList<GeneratedFile> draft)
    {
        var builder = new StringBuilder();
        foreach (var file in draft.OrderBy(file => file.RelativePath, StringComparer.Ordinal))
        {
            builder.Append(file.RelativePath).Append('\n').Append(file.Content).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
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
