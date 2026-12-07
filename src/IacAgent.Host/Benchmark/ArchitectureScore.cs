namespace IacAgent.Host.Benchmark;

/// <summary>Security score shared by Checkov and Trivy. The weights are a fixed choice, not a vendor scale.</summary>
internal static class ArchitectureScore
{
    public const decimal CriticalWeight = 0.30m;
    public const decimal HighWeight = 0.25m;
    public const decimal MediumWeight = 0.02m;
    public const decimal LowWeight = 0.01m;
    /// <summary>
    /// Ceiling on the combined medium and low penalty, so a pile of nitpicks cannot outweigh a real hole.
    /// It was 0.30, which every run observed so far reached, leaving the score a constant 0.70 and the
    /// term worthless inside the quality mix. At 0.60 it does not bind on a design of this size.
    /// </summary>
    public const decimal LightPenaltyCap = 0.60m;

    /// <summary>1 minus the weighted findings, floored at 0, then multiplied by the validate factor. Medium and low together stop at <see cref="LightPenaltyCap"/>. Null when the scan did not run.</summary>
    public static decimal? SArch(int vGate, SeverityCounts? counts)
    {
        if (counts is null)
        {
            return null;
        }

        var light = (MediumWeight * counts.Value.Medium) + (LowWeight * counts.Value.Low);
        var penalty = (CriticalWeight * counts.Value.Critical) + (HighWeight * counts.Value.High) + (light > LightPenaltyCap ? LightPenaltyCap : light);
        var inner = penalty >= 1m ? 0m : 1m - penalty;
        return vGate * inner;
    }
}

/// <summary>One scanner grade. Info and an unknown grade count as <see cref="Low"/>.</summary>
internal enum FindingSeverity
{
    Critical,
    High,
    Medium,
    Low,
}

/// <summary>How many failed checks fall in each grade.</summary>
internal readonly record struct SeverityCounts(int Critical, int High, int Medium, int Low);
