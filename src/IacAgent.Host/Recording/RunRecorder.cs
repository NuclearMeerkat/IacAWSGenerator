using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using IacAgent.Core;
using IacAgent.Host.Configuration;
using IacAgent.Host.Doctor;
using IacAgent.Host.Redaction;
using IacAgent.Host.Terraform;


namespace IacAgent.Host.Recording;

/// <summary>Writes run.json for a single generate invocation.</summary>
public sealed class RunRecorder : IRunRecorder
{
    private readonly GenerateRequest _request;
    private readonly Redactor _redactor;
    private readonly string? _strongModel;
    private readonly string? _cheapModel;
    private readonly string _security;
    private readonly string _runId;

    /// <summary>Gets the id used for run.json and the temporary workspace.</summary>
    public string RunId => _runId;
    private readonly DateTime _startedAtUtc;
    private readonly Stopwatch _stopwatch;
    private readonly List<RunIterationDocument> _iterations = [];
    private readonly List<string> _assumptions = [];
    private List<string> _files = [];
    private TerraformResourceInventory.Result _resources = new(0, new Dictionary<string, int>());
    private int _inputTokens;
    private int _outputTokens;
    private long _decodeMs;
    private decimal? _costUsd;
    private string _terraform = string.Empty;
    private string _checkov = string.Empty;
    private string? _error;
    private RunExistingDocument? _existing;

    /// <summary>Starts timing a run.</summary>
    public RunRecorder(GenerateRequest request, IEnumerable<IRedactionRule> rules, string strongModel, string cheapModel, string security)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rules);
        _request = request;
        _redactor = new Redactor(rules);
        _strongModel = strongModel;
        _cheapModel = cheapModel;
        _security = string.IsNullOrWhiteSpace(security) ? "baseline" : security;
        _runId = Guid.NewGuid().ToString("D");
        _startedAtUtc = DateTime.UtcNow;
        _stopwatch = Stopwatch.StartNew();
    }

    /// <summary>Adds assumptions collected from agents.</summary>
    public void AddAssumptions(IEnumerable<string> assumptions)
    {
        ArgumentNullException.ThrowIfNull(assumptions);
        _assumptions.AddRange(assumptions);
    }

    /// <inheritdoc />
    public void RecordIteration(IterationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _inputTokens += record.Tokens.Input;
        _outputTokens += record.Tokens.Output;
        _decodeMs += record.Tokens.DecodeMs;
        _iterations.Add(new RunIterationDocument
        {
            Index = record.Index,
            Gates = record.Gates.Select(gate => new RunGateDocument
            {
                Name = gate.Name,
                Passed = gate.Passed,
                IssueCount = gate.IssueCount,
                BlockingCount = gate.BlockingCount,
                DurationMs = gate.DurationMs,
            }).ToList(),
            Tokens = new RunTokensDocument
            {
                Input = record.Tokens.Input,
                Output = record.Tokens.Output,
                DecodeMs = record.Tokens.DecodeMs,
            },
            BlockingIssues = record.Gates.Sum(gate => gate.BlockingCount),
            AdvisoryIssues = record.Gates.Sum(gate => gate.IssueCount - gate.BlockingCount),
            CostUsd = record.Tokens.CostUsd,
            ToolCalls = record.ToolCalls is null or { Count: 0 } ? null : record.ToolCalls,
            ToolMs = record.ToolMs,
            ToolLog = ToolLog(record.ToolLog),
            DeveloperFailure = record.DeveloperFailure is null ? null : _redactor.Redact(record.DeveloperFailure),
            Blocking = Blocking(record.Results),
        });
        _costUsd = SumCost(_costUsd, record.Tokens.CostUsd);
    }

    /// <summary>Redacted, because an answer can quote a file and a file can hold a secret.</summary>
    private List<RunToolCallDocument>? ToolLog(IReadOnlyList<ToolCallRecord>? calls)
    {
        return calls is null or { Count: 0 }
            ? null
            : calls.Select(call => new RunToolCallDocument
            {
                Tool = call.Tool,
                Input = _redactor.Redact(call.Input),
                Answer = _redactor.Redact(call.Answer),
                Ran = call.Ran,
            }).ToList();
    }

    /// <summary>The longest message kept per issue: a Terraform diagnostic fits, a stack dump does not.</summary>
    private const int IssueMessageLength = 300;

    /// <summary>Redacted, because a diagnostic can quote a line of configuration.</summary>
    private List<RunIssueDocument>? Blocking(IReadOnlyList<GateResult>? results)
    {
        var issues = (results ?? [])
            .SelectMany(result => result.Issues.Where(issue => issue.IsBlocking).Select(issue => new RunIssueDocument
            {
                Gate = result.GateName,
                File = issue.File,
                Line = issue.Line,
                Rule = issue.RuleId,
                Message = Shorten(_redactor.Redact(issue.Message)),
            }))
            .ToList();
        return issues.Count == 0 ? null : issues;
    }

    private static string Shorten(string message)
    {
        return message.Length <= IssueMessageLength ? message : message[..IssueMessageLength] + "…";
    }

    /// <summary>Adds tokens from a call that happened after the iteration was recorded.</summary>
    public void Include(TokenCount tokens)
    {
        if (tokens.Input == 0 && tokens.Output == 0 && tokens.CostUsd is null && tokens.DecodeMs == 0)
        {
            return;
        }

        _inputTokens += tokens.Input;
        _outputTokens += tokens.Output;
        _decodeMs += tokens.DecodeMs;
        _costUsd = SumCost(_costUsd, tokens.CostUsd);
        if (_iterations.Count == 0)
        {
            return;
        }

        var last = _iterations[^1];
        _iterations[^1] = new RunIterationDocument
        {
            Index = last.Index,
            Gates = last.Gates,
            Tokens = new RunTokensDocument
            {
                Input = last.Tokens.Input + tokens.Input,
                Output = last.Tokens.Output + tokens.Output,
                DecodeMs = last.Tokens.DecodeMs + tokens.DecodeMs,
            },
            BlockingIssues = last.BlockingIssues,
            AdvisoryIssues = last.AdvisoryIssues,
            CostUsd = SumCost(last.CostUsd, tokens.CostUsd),
            ToolCalls = last.ToolCalls,
            ToolMs = last.ToolMs,
            ToolLog = last.ToolLog,
            DeveloperFailure = last.DeveloperFailure,
            Blocking = last.Blocking,
        };
    }

    /// <summary>Records the relative paths this run wrote.</summary>
    public void SetFiles(IEnumerable<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        _files = files.Select(file => file.Replace('\\', '/').TrimStart('/')).ToList();
    }

    /// <summary>Records the resource count for the final files.</summary>
    internal void SetResources(TerraformResourceInventory.Result resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _resources = resources;
    }

    /// <summary>
    /// Records what the directory already held and how many findings were left to its owner.
    /// </summary>
    /// <remarks>
    /// Without this a brownfield run reports "Gates passed" while blocking findings remain in files
    /// it was right not to touch, and a reader takes that to mean the whole project is clean.
    /// </remarks>
    public void SetExisting(ExistingConfiguration existing, int notOurs)
    {
        ArgumentNullException.ThrowIfNull(existing);
        _existing = existing.IsEmpty
            ? null
            : new RunExistingDocument
            {
                Files = existing.Files.Count,
                Resources = existing.Resources.Count,
                Named = existing.Named.Count,
                NotOurs = notOurs,
            };
    }

    /// <summary>Records terraform and checkov versions for this run.</summary>
    public void SetTools(string terraform, string checkov)
    {
        _terraform = terraform;
        _checkov = checkov;
    }

    /// <summary>Stores the first line of a failure. Secrets are removed when the file is written.</summary>
    public void SetError(string? error)
    {
        _error = error;
    }

    /// <inheritdoc />
    public async Task WriteAsync(string outputDirectory, RunOutcome outcome, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        _stopwatch.Stop();
        var document = CreateDocument(outcome);
        Directory.CreateDirectory(outputDirectory);
        var json = JsonSerializer.Serialize(document, RunJsonContext.Default.RunDocument);
        var path = Path.Combine(outputDirectory, "run.json");
        await File.WriteAllTextAsync(path, json, cancellationToken).ConfigureAwait(false);
    }

    private RunDocument CreateDocument(RunOutcome outcome)
    {
        return new RunDocument
        {
            SchemaVersion = 3,
            RunId = _runId,
            StartedAtUtc = _startedAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            DurationMs = _stopwatch.ElapsedMilliseconds,
            Profile = _request.Profile,
            Prompt = _redactor.Redact(_request.Prompt),
            Security = _security,
            ToolVersion = _request.ToolVersion,
            Tools = new RunToolsDocument { Terraform = _terraform, Checkov = _checkov },
            Models = new RunModelsDocument
            {
                Strong = string.IsNullOrWhiteSpace(_strongModel) ? _request.ModelStrong ?? string.Empty : _strongModel,
                Cheap = string.IsNullOrWhiteSpace(_cheapModel) ? _request.ModelCheap ?? string.Empty : _cheapModel,
                Provider = string.IsNullOrWhiteSpace(_request.Endpoint) ? "openrouter" : "local",
                Temperature = _request.Temperature,
                FunctionCalling = FunctionCalling.Label(_request.Tools, _iterations.Sum(iteration => iteration.ToolCalls?.Values.Sum() ?? 0)),
            },
            Tokens = new RunTokensDocument
            {
                Input = _inputTokens,
                Output = _outputTokens,
                DecodeMs = _decodeMs,
            },
            Iterations = _iterations,
            Files = _files,
            Existing = _existing,
            Resources = new RunResourcesDocument
            {
                Count = _resources.Count,
                Types = _resources.Types.ToDictionary(pair => pair.Key, pair => pair.Value),
            },
            Assumptions = _assumptions.Select(_redactor.Redact).ToList(),
            Outcome = outcome.ToString(),
            CostUsd = _costUsd,
            Error = _error is null ? null : _redactor.Redact(_error),
        };
    }

    private static decimal? SumCost(decimal? left, decimal? right)
    {
        if (left is null && right is null)
        {
            return null;
        }

        return (left ?? 0m) + (right ?? 0m);
    }
}
