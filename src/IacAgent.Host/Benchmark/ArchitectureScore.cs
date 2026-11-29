namespace IacAgent.Host.Benchmark;

/// <summary>Security score shared by Checkov and Trivy. The weights are a fixed choice, not a vendor scale.</summary>
internal static class ArchitectureScore
{
    public const decimal HighWeight = 0.25m;
    public const decimal LowWeight = 0.02m;

    /// <summary>1 minus the weighted findings, floored at 0, then multiplied by the validate factor. Null when the scan did not run.</summary>
    public static decimal? SArch(int vGate, SeverityCounts? counts)
    {
        if (counts is null)
        {
            return null;
        }

        var penalty = (HighWeight * counts.Value.High) + (LowWeight * counts.Value.Low);
        var inner = penalty >= 1m ? 0m : 1m - penalty;
        return vGate * inner;
    }
}

/// <summary>How many failed checks fall in the heavy bucket and the light bucket.</summary>
internal readonly record struct SeverityCounts(int High, int Low);
