using IacAgent.Core;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Pipeline;

/// <summary>
/// Freezes what the target directory held before the run, once.
/// </summary>
/// <remarks>
/// Taken before the first developer call and never refreshed. If "pre-existing" meant whatever is on
/// disk at the moment of asking, then a greenfield run would write <c>main.tf</c> in iteration one
/// and treat it as somebody else's work in iteration two, asking permission to modify what it had
/// just written. Ownership is decided by when a thing came into being.
/// </remarks>
internal static class ExistingSnapshot
{
    /// <summary>Reads the directory and seeds the workspace with whatever was already there.</summary>
    /// <remarks>
    /// Files a previous run of this tool recorded are excluded: they are the tool's own output, so
    /// the new run owns them. Counting them as somebody else's work would mean a second
    /// <c>generate</c> in the same directory refused to regenerate what the first one wrote.
    /// </remarks>
    public static ExistingConfiguration Take(
        string outputDirectory,
        string workspace,
        string prompt,
        IReadOnlyList<string>? authorised = null)
    {
        ArgumentNullException.ThrowIfNull(outputDirectory);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(prompt);
        var project = ConfigurationReader.Read(outputDirectory);
        if (project is null)
        {
            return ExistingConfiguration.None;
        }

        var ours = RunWorkspace.PreviouslyWritten(outputDirectory)
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var theirs = project.Files.Where(file => !ours.Contains(file)).ToList();
        if (theirs.Count == 0)
        {
            return ExistingConfiguration.None;
        }

        var addresses = Declared(outputDirectory, theirs);
        var named = Named(addresses, prompt)
            .Concat((authorised ?? []).Where(address => addresses.Contains(address, StringComparer.Ordinal)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var snapshot = new ExistingConfiguration(theirs, addresses, named);
        WorkspaceFiles.Seed(workspace, outputDirectory, theirs);

        // State comes too, read-only. It is the stronger half of destroy detection: the snapshot says
        // what was declared, state says what exists. It is never written back -- a run publishes only
        // the paths it recorded, and the writer skips .tfstate outright.
        WorkspaceFiles.Seed(workspace, outputDirectory, ["terraform.tfstate"]);
        return snapshot;
    }

    /// <summary>Addresses declared by the files the run did not write, read file by file.</summary>
    private static IReadOnlyList<string> Declared(string directory, IReadOnlyList<string> files)
    {
        var addresses = new List<string>();
        foreach (var file in files)
        {
            try
            {
                var text = File.ReadAllText(Path.Combine(directory, file));
                addresses.AddRange(HclReader.Read(text)
                    .Where(block => block.Type != HclReader.SettingsType && !block.Type.StartsWith(HclReader.ProviderPrefix, StringComparison.Ordinal))
                    .Select(block => block.Type + "." + block.Name));
            }
            catch (IOException)
            {
            }
        }

        return addresses;
    }

    /// <summary>
    /// Which existing addresses the request named, and therefore authorised changing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Matches the whole address, or the resource label on its own. The rule is deliberately plain,
    /// and it is safe to be plain because the failure is one-sided: a name this misses leaves the
    /// resource protected and the tool asks about it, whereas a name it invents hands out permission
    /// nobody gave.
    /// </para>
    /// <para>
    /// Hence <see cref="Generic"/>. Labels like <c>main</c> and <c>default</c> are both the
    /// commonest Terraform convention and ordinary English words, so "use the main region" would
    /// otherwise grant permission to change <c>aws_vpc.main</c>. Length alone is too crude a
    /// proxy — <c>main</c> and <c>logs</c> are the same length and only one of them is meaningless.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> Named(IReadOnlyList<string> addresses, string prompt)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentNullException.ThrowIfNull(prompt);
        const int shortestLabel = 4;
        var named = new List<string>();
        foreach (var address in addresses)
        {
            if (prompt.Contains(address, StringComparison.OrdinalIgnoreCase))
            {
                named.Add(address);
                continue;
            }

            var label = address[(address.LastIndexOf('.') + 1)..];
            if (label.Length >= shortestLabel
                && !Generic.Contains(label, StringComparer.OrdinalIgnoreCase)
                && ContainsWord(prompt, label))
            {
                named.Add(address);
            }
        }

        return named;
    }

    /// <summary>Labels that identify nothing, because almost every configuration uses them.</summary>
    private static readonly string[] Generic =
    [
        "main", "this", "default", "primary", "example", "test", "current", "shared", "common",
    ];

    private static bool ContainsWord(string text, string word)
    {
        var at = 0;
        while (true)
        {
            at = text.IndexOf(word, at, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return false;
            }

            var beforeOk = at == 0 || !IsWordCharacter(text[at - 1]);
            var afterAt = at + word.Length;
            var afterOk = afterAt >= text.Length || !IsWordCharacter(text[afterAt]);
            if (beforeOk && afterOk)
            {
                return true;
            }

            at = afterAt;
        }
    }

    private static bool IsWordCharacter(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }
}
