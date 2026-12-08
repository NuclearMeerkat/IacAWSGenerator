using IacAgent.Core;
using IacAgent.Host.Redaction;

namespace IacAgent.Host.Pipeline;

/// <summary>
/// Reads and writes <c>.iacagent/</c>, the only state that outlives a single run. The host owns it
/// outright: an agent receives slices of it in an <see cref="AgentContext"/> and never opens a file,
/// which is what keeps a run reproducible and keeps every byte sent to a model inside the redaction
/// rules.
/// </summary>
internal sealed class ContextStore
{
    private const string Directory = ".iacagent";
    private const string Readme = """
        # .iacagent

        State the tool keeps about this project. It is yours: nothing here is written to git unless
        you choose to commit it, and the tool writes no `.gitignore` of its own.

        | File | Kind | If you delete it |
        |---|---|---|
        | `context/requirements.json` | declared | the current reading of your request is lost |
        | `context/decisions.md` | declared | the tool will re-ask what you already answered |

        `requirements.json` is what the orchestrator understood your request to mean, and the brief
        every other agent works from. Read it when the output is not what you expected: the gap is
        usually there rather than in the Terraform.

        `decisions.md` is append-only. Every question asked, answer given and default assumed, with
        the run that produced it. Committing it gives whoever reviews the Terraform the reason it
        looks the way it does.

        No credential is ever written here.
        """;

    private readonly Redactor _redactor;

    private ContextStore(string root, Redactor redactor)
    {
        Root = root;
        _redactor = redactor;
    }

    /// <summary>Gets the <c>.iacagent</c> directory, which sits with the Terraform it describes.</summary>
    public string Root { get; }

    /// <summary>Opens the store for one output directory, creating nothing yet.</summary>
    public static ContextStore For(string outputDirectory, IReadOnlyList<IRedactionRule> rules)
    {
        ArgumentNullException.ThrowIfNull(outputDirectory);
        return new ContextStore(Path.Combine(Path.GetFullPath(outputDirectory), Directory), new Redactor(rules));
    }

    /// <summary>Writes the requirements and appends the decisions, creating the store if needed.</summary>
    /// <remarks>
    /// Called whatever the outcome. A failed run's assumptions are the most useful ones to keep,
    /// because they are what the next attempt should not have to rediscover.
    /// </remarks>
    public async Task WriteAsync(
        string runId,
        string? requirementsJson,
        IReadOnlyList<string> assumptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assumptions);
        var context = Path.Combine(Root, "context");
        System.IO.Directory.CreateDirectory(context);
        await WriteIfMissingAsync(Path.Combine(Root, "README.md"), Readme, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(requirementsJson))
        {
            await File.WriteAllTextAsync(
                Path.Combine(context, "requirements.json"),
                _redactor.Redact(requirementsJson),
                cancellationToken).ConfigureAwait(false);
        }

        if (assumptions.Count > 0)
        {
            await File.AppendAllTextAsync(
                Path.Combine(context, "decisions.md"),
                Entry(runId, assumptions),
                cancellationToken).ConfigureAwait(false);
        }
    }

    private string Entry(string runId, IReadOnlyList<string> assumptions)
    {
        var lines = assumptions.Select(assumption => "- " + _redactor.Redact(assumption).Trim());
        return string.Join(
            Environment.NewLine,
            [$"## {runId}", string.Empty, .. lines, string.Empty, string.Empty]);
    }

    private static async Task WriteIfMissingAsync(string path, string content, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            await File.WriteAllTextAsync(path, content, cancellationToken).ConfigureAwait(false);
        }
    }
}
