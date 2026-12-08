using System.Text.Json;

using IacAgent.Core;
using IacAgent.Host.Init;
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
    private const string FolderName = ".iacagent";
    private const string Readme = """
        # .iacagent

        State the tool keeps about this project. It is yours: nothing here is written to git unless
        you choose to commit it, and the tool writes no `.gitignore` of its own.

        | File | Kind | If you delete it |
        |---|---|---|
        | `context/project.json` | mixed | the root module you chose is lost; the rest is re-read |
        | `context/requirements.json` | declared | the current reading of your request is lost |
        | `context/decisions.md` | declared | the tool will re-ask what you already answered |

        `project.json` is mostly a cache of reading your `.tf` files, refreshed whenever they change.
        The one part that is not is the root module: if this path holds more than one Terraform
        project, it remembers which one you chose. `iacagent init --reset` discards that too.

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
        return new ContextStore(Path.Combine(Path.GetFullPath(outputDirectory), FolderName), new Redactor(rules));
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
        Directory.CreateDirectory(context);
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

    /// <summary>Writes <c>project.json</c>, keeping the root module the user already chose.</summary>
    /// <remarks>
    /// The derived parts are refreshed freely; the root module is declared state, so re-running
    /// <c>init</c> must not silently move the project to a different environment. Only
    /// <paramref name="reset"/> discards it, because people delete a directory to "start fresh" and
    /// should not lose a decision that way.
    /// </remarks>
    public async Task WriteProjectAsync(ProjectDocument document, bool reset, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        var path = ContextPath("project.json");
        var kept = reset ? null : await ReadProjectAsync(cancellationToken).ConfigureAwait(false);
        var merged = kept is null ? document : document with { RootModule = kept.RootModule };
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await WriteIfMissingAsync(Path.Combine(Root, "README.md"), Readme, cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(
            path,
            JsonSerializer.Serialize(merged, ProjectJson.TypeInfo),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads <c>project.json</c>, or null when it is absent or unreadable.</summary>
    public async Task<ProjectDocument?> ReadProjectAsync(CancellationToken cancellationToken)
    {
        var path = ContextPath("project.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize(text, ProjectJson.TypeInfo);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private string ContextPath(string name)
    {
        return Path.Combine(Root, "context", name);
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
