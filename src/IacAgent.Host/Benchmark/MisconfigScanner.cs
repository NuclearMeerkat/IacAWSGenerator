using IacAgent.Core;
using IacAgent.Host.Findings;

namespace IacAgent.Host.Benchmark;

/// <summary>Scans a finished Terraform directory. A missing tool or unreadable output leaves that score empty.</summary>
internal sealed class MisconfigScanner(IProcessRunner runner) : IArchitectureScanner
{
    public async Task<SeverityCounts?> CheckovAsync(string directory, CancellationToken cancellationToken)
    {
        var output = await RunAsync("checkov", ["-d", ".", "--framework", "terraform", "-o", "json", "--quiet"], directory, cancellationToken).ConfigureAwait(false);
        var ids = output is null ? null : MisconfigFindings.CheckovIds(output);
        return ids is null ? null : CheckovSeverityCatalog.Count(ids);
    }

    /// <summary>
    /// Skips .iacagent: its runs folder keeps earlier runs' Terraform, and unlike Checkov, Trivy
    /// descends into hidden folders, so a reused directory would score resources the run removed.
    /// </summary>
    public async Task<SeverityCounts?> TrivyAsync(string directory, CancellationToken cancellationToken)
    {
        var output = await RunAsync(
            "trivy",
            ["config", "--format", "json", "--quiet", "--skip-check-update", "--exit-code", "0", "--skip-dirs", ".iacagent", "."],
            directory,
            cancellationToken).ConfigureAwait(false);
        var severities = output is null ? null : MisconfigFindings.TrivySeverities(output);
        return severities is null ? null : MisconfigFindings.CountTrivy(severities);
    }

    /// <summary>
    /// The standing charge only: a scan with no usage file, so anything metered per request or per
    /// gigabyte reads as zero. This is the figure the 7 December baseline recorded, and its meaning
    /// must not move under the same column name.
    /// </summary>
    public Task<decimal?> MonthlyFixedUsdAsync(string directory, CancellationToken cancellationToken)
    {
        return PriceAsync(directory, load: null, cancellationToken);
    }

    /// <summary>
    /// The cost at the small reference load (1 million requests and 50 GB a month). A separate column
    /// from the fixed figure, so a reader always knows which assumption a number carries.
    /// </summary>
    public Task<decimal?> MonthlyLoadUsdAsync(string directory, CancellationToken cancellationToken)
    {
        return PriceAsync(directory, UsageLoad.Small, cancellationToken);
    }

    /// <summary>
    /// Prices a scratch copy. Infracost reads any infracost.yml it finds, so scanning the result folder
    /// directly would let a stray usage file decide which of the two figures came out, and writing one
    /// there would change a run's recorded artifacts after the fact.
    /// </summary>
    private async Task<decimal?> PriceAsync(string directory, UsageLoad? load, CancellationToken cancellationToken)
    {
        var scratch = Directory.CreateTempSubdirectory("iacagent-price-").FullName;
        try
        {
            CopyConfiguration(directory, scratch);
            if (load is not null && !InfracostUsage.TryWrite(scratch, load))
            {
                return null;
            }

            var output = await RunAsync(
                "infracost",
                ["scan", ".", "--json", "--currency", "USD", "--no-color"],
                scratch,
                cancellationToken).ConfigureAwait(false);
            return output is null ? null : MonthlyCostReader.FixedUsd(output);
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    private static readonly string[] SkippedFolders = [".iacagent", ".terraform", ".git"];

    private static void CopyConfiguration(string source, string destination)
    {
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

            var target = Path.Combine(destination, name);
            Directory.CreateDirectory(target);
            CopyConfiguration(folder, target);
        }
    }

    private async Task<string?> RunAsync(string fileName, IReadOnlyList<string> arguments, string directory, CancellationToken cancellationToken)
    {
        try
        {
            var result = await runner.RunAsync(fileName, arguments, directory, cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(result.StandardOutput) ? null : result.StandardOutput;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
