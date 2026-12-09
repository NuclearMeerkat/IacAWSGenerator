using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Terraform;

/// <summary>
/// Copies a configuration into a scratch folder, so a checker can run on it without touching the
/// original: a price scan that must not see a stray usage file, or a draft check that must not
/// change the workspace the gates will read.
/// </summary>
internal static class ConfigurationCopy
{
    /// <summary>
    /// Folders that are not configuration. <c>.terraform</c> holds downloaded providers (hundreds of
    /// megabytes, and <c>init</c> restores them from the plugin cache), <c>.iacagent</c> holds earlier
    /// runs' Terraform, which would be scanned as if it were part of this one.
    /// </summary>
    private static readonly string[] SkippedFolders = [".iacagent", ".terraform", ".git"];

    /// <summary>Copies every file and folder of <paramref name="source"/> except the skipped ones and the Infracost usage files.</summary>
    public static void Copy(string source, string destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            var name = Path.GetFileName(file);
            if (name is InfracostUsage.ProjectFile or InfracostUsage.UsageFile)
            {
                continue;
            }

            File.Copy(file, Path.Combine(destination, name));
        }

        foreach (var folder in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(folder);
            if (SkippedFolders.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            Copy(folder, Path.Combine(destination, name));
        }
    }
}
