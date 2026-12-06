namespace IacAgent.Host.Benchmark;

/// <summary>Combines the run scores. Alpha is the cost sensitivity, 0.5.</summary>
internal static class QualityScore
{
    public const decimal BaseWeight = 0.60m;
    public const decimal ArchWeight = 0.30m;
    public const decimal PerfWeight = 0.10m;
    public const decimal Alpha = 0.5m;

    /// <summary>100 times functional fit times the security and time adjustment. Null when any score is missing.</summary>
    public static decimal? SQuality(decimal? sFunc, decimal? sArch, decimal? sPerf)
    {
        if (sFunc is null || sArch is null || sPerf is null)
        {
            return null;
        }

        var adjustment = BaseWeight + (ArchWeight * sArch.Value) + (PerfWeight * sPerf.Value);
        return 100m * sFunc.Value * adjustment;
    }

    /// <summary>Quality divided by cost to the power of alpha. Null when quality is missing or cost is missing or zero.</summary>
    public static decimal? Efficiency(decimal? quality, decimal? costUsd)
    {
        if (quality is null || costUsd is null || costUsd.Value <= 0m)
        {
            return null;
        }

        return quality.Value / Pow(costUsd.Value, Alpha);
    }

    private static decimal Pow(decimal value, decimal exponent)
    {
        return (decimal)Math.Pow((double)value, (double)exponent);
    }
}
