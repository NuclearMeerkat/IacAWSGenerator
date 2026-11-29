namespace IacAgent.Host.Benchmark;

/// <summary>Runs Checkov and Trivy so the benchmark can score them separately. A null result means that scanner did not produce a report.</summary>
internal interface IArchitectureScanner
{
    Task<SeverityCounts?> CheckovAsync(string directory, CancellationToken cancellationToken);

    Task<SeverityCounts?> TrivyAsync(string directory, CancellationToken cancellationToken);
}
