using IacAgent.Core;

namespace IacAgent.Host.Terraform;

/// <summary>
/// Reads an existing configuration off disk, deterministically and with no model call. Deliberately
/// no model: a summary of somebody's infrastructure would go stale the moment a file changed, leaving
/// two descriptions of reality that disagree, whereas re-reading the files costs milliseconds.
/// </summary>
internal static class ConfigurationReader
{
    private static readonly string[] Skipped = [".terraform", ".iacagent", ".git", "node_modules"];

    /// <summary>Reads one directory as a root module, or returns null when it holds no Terraform.</summary>
    public static TerraformProject? Read(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        var full = Path.GetFullPath(directory);
        if (!Directory.Exists(full))
        {
            return null;
        }

        var paths = Directory.EnumerateFiles(full, "*.tf", SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (paths.Count == 0)
        {
            return null;
        }

        var blocks = new List<TerraformResource>();
        var locals = new Dictionary<string, string>(StringComparer.Ordinal);
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var file = HclReader.ReadFile(ReadText(path));
            blocks.AddRange(file.Resources);
            Merge(locals, file.Locals);
            Merge(variables, file.Variables);
        }

        var bound = LiteralBinding.Apply(blocks, locals, variables);
        var settings = bound.FirstOrDefault(block => block.Type == HclReader.SettingsType);
        return new TerraformProject(
            full,
            paths.Select(Path.GetFileName).OfType<string>().ToList(),
            bound,
            Attribute(settings, "required_version"),
            Attribute(settings, "required_providers.aws.version"),
            Attribute(settings, "backend"),
            Modules(bound),
            HasState(full),
            Initialised(full));
    }

    /// <summary>
    /// Every directory under <paramref name="root"/> that holds Terraform, the root itself included.
    /// More than one means more than one root module, which is the case that has to be asked about
    /// rather than guessed: writing into the wrong environment is not a recoverable mistake.
    /// </summary>
    public static IReadOnlyList<string> FindConfigurations(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var full = Path.GetFullPath(root);
        return Directory.Exists(full) ? Walk(full).ToList() : [];
    }

    /// <summary>
    /// Freezes what existed before the run. The snapshot is taken once and never refreshed, so a file
    /// this run writes is absent from it and therefore owned for every later iteration.
    /// </summary>
    public static ExistingConfiguration Snapshot(TerraformProject? project, IReadOnlyList<string> named)
    {
        ArgumentNullException.ThrowIfNull(named);
        if (project is null)
        {
            return ExistingConfiguration.None;
        }

        var addresses = project.Addresses;
        return new ExistingConfiguration(
            project.Files,
            addresses,
            named.Where(address => addresses.Contains(address, StringComparer.Ordinal)).ToList());
    }

    private static IEnumerable<string> Walk(string directory)
    {
        if (Directory.EnumerateFiles(directory, "*.tf", SearchOption.TopDirectoryOnly).Any())
        {
            yield return directory;
        }

        // Sorted, because Linux lists folders in no fixed order and the position is what a user picks
        // by number and what auto-approve takes first.
        var children = Directory.EnumerateDirectories(directory)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ThenBy(path => path, StringComparer.Ordinal);
        foreach (var child in children)
        {
            var name = Path.GetFileName(child);
            if (Skipped.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var found in Walk(child))
            {
                yield return found;
            }
        }
    }

    private static IReadOnlyList<ModuleReference> Modules(IReadOnlyList<TerraformResource> blocks)
    {
        return blocks
            .Where(block => block.Type == HclReader.ModuleType)
            .Select(block => new ModuleReference(
                block.Name,
                Attribute(block, "source") ?? string.Empty,
                Attribute(block, "version")))
            .ToList();
    }

    private static string? Attribute(TerraformResource? block, string key)
    {
        return block is not null && block.Attributes.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;
    }

    private static bool HasState(string directory)
    {
        return File.Exists(Path.Combine(directory, "terraform.tfstate"))
            || Directory.EnumerateFiles(directory, "*.tfstate", SearchOption.TopDirectoryOnly).Any();
    }

    private static bool Initialised(string directory)
    {
        return Directory.Exists(Path.Combine(directory, ".terraform"))
            || File.Exists(Path.Combine(directory, ".terraform.lock.hcl"));
    }

    private static string ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }

    private static void Merge(Dictionary<string, string> into, IReadOnlyDictionary<string, string> from)
    {
        foreach (var pair in from)
        {
            into[pair.Key] = pair.Value;
        }
    }
}
