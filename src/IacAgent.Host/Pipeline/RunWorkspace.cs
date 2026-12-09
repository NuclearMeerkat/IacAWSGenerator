namespace IacAgent.Host.Pipeline;

/// <summary>Keeps one run's files away from the output directory until the run finishes.</summary>
internal static class RunWorkspace
{
    public static string Create(string runId)
    {
        var workspace = Path.Combine(Path.GetTempPath(), "iacagent", runId);
        Directory.CreateDirectory(workspace);
        return workspace;
    }

    public static void Publish(string workspace, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        foreach (var relative in ReadFiles(Path.Combine(outputDirectory, "run.json")))
        {
            DeleteInside(outputDirectory, relative);
        }

        CopyIfExists(workspace, outputDirectory, "run.json");
        CopyIfExists(workspace, outputDirectory, "escalation.md");
        CopyIfExists(workspace, outputDirectory, "review.md");
        foreach (var relative in ReadFiles(Path.Combine(workspace, "run.json")))
        {
            CopyIfExists(workspace, outputDirectory, relative);
        }

        CopyIfExists(workspace, outputDirectory, InfracostProject);
        CopyIfExists(workspace, outputDirectory, InfracostUsageFile);
        Archive(outputDirectory);
    }

    private const string InfracostProject = "infracost.yml";
    private const string InfracostUsageFile = "infracost-usage.yml";

    /// <summary>
    /// Keeps a copy under <c>.iacagent/runs/&lt;runId&gt;/</c>. The copy at the output root stays,
    /// because the benchmark reads <c>run.json</c> from there.
    /// </summary>
    private static void Archive(string outputDirectory)
    {
        var runJson = Path.Combine(outputDirectory, "run.json");
        if (!File.Exists(runJson))
        {
            return;
        }

        string? runId;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(runJson));
            runId = document.RootElement.TryGetProperty("runId", out var id) ? id.GetString() : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(runId) || runId.IndexOfAny(['/', '\\', ':']) >= 0)
        {
            return;
        }

        var folder = ".iacagent/runs/" + runId;
        CopyArchived(outputDirectory, folder, "run.json");
        CopyArchived(outputDirectory, folder, "escalation.md");
        CopyArchived(outputDirectory, folder, "review.md");
        CopyArchived(outputDirectory, folder, InfracostProject);
        CopyArchived(outputDirectory, folder, InfracostUsageFile);
        foreach (var relative in ReadFiles(runJson))
        {
            CopyArchived(outputDirectory, folder, relative);
        }
    }

    private static void CopyArchived(string outputDirectory, string folder, string relative)
    {
        if (!TryInside(outputDirectory, relative, out var source) || !File.Exists(source))
        {
            return;
        }

        var archived = folder + "/" + relative.Replace('\\', '/');
        if (!TryInside(outputDirectory, archived, out var destination))
        {
            return;
        }

        var parent = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.Copy(source, destination, overwrite: true);
    }

    public static void Delete(string workspace)
    {
        if (Directory.Exists(workspace))
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    /// <summary>
    /// The paths a previous run recorded in <paramref name="directory"/>, or none when there was no
    /// previous run.
    /// </summary>
    /// <remarks>
    /// These were written by this tool, so a later run owns them. Treating them as pre-existing would
    /// mean re-running <c>generate</c> in the same directory refused to regenerate its own output.
    /// </remarks>
    public static IReadOnlyList<string> PreviouslyWritten(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        return ReadFiles(Path.Combine(directory, "run.json"));
    }

    private static IReadOnlyList<string> ReadFiles(string runJsonPath)
    {
        if (!File.Exists(runJsonPath))
        {
            return [];
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(runJsonPath));
            if (!document.RootElement.TryGetProperty("files", out var files) || files.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                return [];
            }

            return files.EnumerateArray().Select(item => item.GetString() ?? string.Empty).Where(path => path.Length > 0).ToList();
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }

    private static void CopyIfExists(string workspace, string outputDirectory, string relative)
    {
        if (relative is "run.json" or "escalation.md" or "review.md")
        {
            var source = Path.Combine(workspace, relative);
            if (File.Exists(source))
            {
                File.Copy(source, Path.Combine(outputDirectory, relative), overwrite: true);
            }

            return;
        }

        if (!TryInside(workspace, relative, out var sourcePath) || !File.Exists(sourcePath) || !TryInside(outputDirectory, relative, out var destination))
        {
            return;
        }

        var parent = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.Copy(sourcePath, destination, overwrite: true);
    }

    private static void DeleteInside(string root, string relative)
    {
        if (TryInside(root, relative, out var path) && File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static bool TryInside(string root, string relative, out string fullPath)
    {
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        if (normalized.Contains("..", StringComparison.Ordinal)
            || Path.IsPathRooted(normalized)
            || normalized.Equals(".terraform.lock.hcl", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(".terraform/", StringComparison.OrdinalIgnoreCase))
        {
            fullPath = string.Empty;
            return false;
        }

        fullPath = Path.GetFullPath(Path.Combine(root, normalized));
        var prefix = Path.GetFullPath(root + Path.DirectorySeparatorChar);
        return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
