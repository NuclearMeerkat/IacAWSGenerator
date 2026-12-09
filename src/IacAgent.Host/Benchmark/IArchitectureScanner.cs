using IacAgent.Host.Findings;

namespace IacAgent.Host.Benchmark;

/// <summary>Runs Checkov and Trivy so the benchmark can score them separately. A null result means that scanner did not produce a report.</summary>
internal interface IArchitectureScanner
{
    Task<SeverityCounts?> CheckovAsync(string directory, CancellationToken cancellationToken);

    Task<SeverityCounts?> TrivyAsync(string directory, CancellationToken cancellationToken);

    /// <summary>Monthly charges that follow from the configuration alone. Null when Infracost did not report a total.</summary>
    Task<decimal?> MonthlyFixedUsdAsync(string directory, CancellationToken cancellationToken);

    /// <summary>
    /// Monthly cost at the task's load. Null when a usage-metered type has no load-table row, because
    /// pricing that type at zero would understate the bill.
    /// </summary>
    Task<decimal?> MonthlyLoadUsdAsync(string directory, UsageLoad load, CancellationToken cancellationToken);
}

/// <summary>What the post-run scanners found. Each part is null when its tool did not run.</summary>
internal readonly record struct ScanResults(SeverityCounts? Checkov, SeverityCounts? Trivy, decimal? MonthlyFixedUsd, decimal? MonthlyLoadUsd = null)
{
    public static ScanResults None { get; } = new(null, null, null);
}
