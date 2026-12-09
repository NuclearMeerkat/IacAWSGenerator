using IacAgent.Core;

namespace IacAgent.Host.Pipeline;

internal static class WorkspaceFiles
{
    /// <summary>Keeps earlier files and replaces only the paths present in the update.</summary>
    public static List<GeneratedFile> Merge(IReadOnlyList<GeneratedFile> current, IReadOnlyList<GeneratedFile> updates)
    {
        var merged = new Dictionary<string, GeneratedFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in current)
        {
            merged[Key(file.RelativePath)] = file;
        }

        foreach (var file in updates)
        {
            merged[Key(file.RelativePath)] = file;
        }

        return merged.Values.ToList();
    }

    /// <summary>
    /// Copies the Terraform that was already in <paramref name="source"/> into the workspace, so the
    /// gates see one configuration rather than half of one.
    /// </summary>
    /// <remarks>
    /// Without this, <c>terraform validate</c> would fail on every reference into the user's own
    /// files — a <c>var.environment</c> they declared, a bucket the new code attaches a policy to.
    /// The copies are never published back: <see cref="RunWorkspace.Publish"/> copies only the paths
    /// the run recorded, so the originals are left exactly as they were.
    /// </remarks>
    public static void Seed(string workspace, string source, IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        Directory.CreateDirectory(workspace);
        foreach (var relative in files)
        {
            var from = Resolve(source, relative);
            var to = Resolve(workspace, relative);
            if (from is null || to is null || !File.Exists(from))
            {
                continue;
            }

            var parent = Path.GetDirectoryName(to);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(from, to, overwrite: true);
        }
    }

    /// <summary>Writes the run's files, deleting the ones it wrote before and keeping everything else.</summary>
    /// <param name="directory">The workspace.</param>
    /// <param name="files">What the run has written so far.</param>
    /// <param name="keep">
    /// Paths that existed before the run. Deleting these would be data loss, and they are present
    /// only because the gates need them to resolve references.
    /// </param>
    public static void ReplaceTerraformFiles(string directory, IReadOnlyList<GeneratedFile> files, IReadOnlyList<string>? keep = null)
    {
        Directory.CreateDirectory(directory);
        var protectedPaths = (keep ?? []).Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in Directory.EnumerateFiles(directory, "*.tf"))
        {
            if (!protectedPaths.Contains(Key(Path.GetFileName(existing))))
            {
                File.Delete(existing);
            }
        }

        Write(directory, files);
    }

    /// <summary>
    /// Writes <paramref name="files"/> over whatever is in <paramref name="directory"/>, replacing only
    /// the paths given. Throws for a path outside the directory; never writes state files.
    /// </summary>
    public static void Write(string directory, IReadOnlyList<GeneratedFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        foreach (var file in files)
        {
            var destination = Resolve(directory, file.RelativePath);
            if (destination is null)
            {
                throw new InvalidOperationException($"Refusing to write '{file.RelativePath}' outside the output directory.");
            }

            if (Normalize(file.RelativePath).EndsWith(".tfstate", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(destination, file.Content);
        }
    }

    /// <summary>Reads the generated files back from disk, keeping the original content when a path is unsafe or missing.</summary>
    public static IReadOnlyList<GeneratedFile> Read(string directory, IReadOnlyList<GeneratedFile> files)
    {
        return files.Select(file => Read(directory, file)).ToList();
    }

    private static GeneratedFile Read(string directory, GeneratedFile file)
    {
        var path = Resolve(directory, file.RelativePath);
        if (path is null || !File.Exists(path))
        {
            return file;
        }

        return file with { Content = File.ReadAllText(path) };
    }

    private static string? Resolve(string directory, string relativePath)
    {
        var relative = Normalize(relativePath);
        if (relative.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(relativePath))
        {
            return null;
        }

        var destination = Path.GetFullPath(Path.Combine(directory, relative));
        var root = Path.GetFullPath(directory + Path.DirectorySeparatorChar);
        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return destination;
    }

    private static string Normalize(string path)
    {
        return path.Replace('\\', '/').TrimStart('/');
    }

    private static string Key(string path)
    {
        return Normalize(path);
    }
}
