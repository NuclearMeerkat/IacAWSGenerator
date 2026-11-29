using IacAgent.Core;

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

    public async Task<SeverityCounts?> TrivyAsync(string directory, CancellationToken cancellationToken)
    {
        var output = await RunAsync(
            "trivy",
            ["config", "--format", "json", "--quiet", "--skip-check-update", "--exit-code", "0", "."],
            directory,
            cancellationToken).ConfigureAwait(false);
        var severities = output is null ? null : MisconfigFindings.TrivySeverities(output);
        return severities is null ? null : MisconfigFindings.CountTrivy(severities);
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
