namespace IacAgent.Host.Benchmark;

/// <summary>Combines the run scores. Alpha is the cost sensitivity, 0.5.</summary>
internal static class QualityScore
{
    public const decimal BaseWeight = 0.70m;
    public const decimal ArchWeight = 0.30m;
    public const decimal Alpha = 0.5m;

    /// <summary>
    /// 100 times functional fit times the security adjustment, so security can lower a perfect
    /// functional score by at most 30 percent. Null when either score is missing.
    /// </summary>
    /// <remarks>
    /// Decode and tool time are deliberately absent. They describe the run that produced the
    /// configuration rather than the configuration itself, and the research question already counts
    /// time on the cost side. While time sat in here the whole score reduced to a straight line in
    /// it, because the other terms did not vary.
    /// </remarks>
    public static decimal? SQuality(decimal? sFunc, decimal? sArch)
    {
        if (sFunc is null || sArch is null)
        {
            return null;
        }

        return 100m * sFunc.Value * (BaseWeight + (ArchWeight * sArch.Value));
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
