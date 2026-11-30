namespace IacAgent.Host.Benchmark;

/// <summary>Combines the run scores. Gamma is the balanced price weight, 0.5.</summary>
internal static class QualityScore
{
    public const decimal FuncWeight = 0.60m;
    public const decimal ArchWeight = 0.30m;
    public const decimal PerfWeight = 0.10m;
    public const decimal Gamma = 0.5m;
    public const decimal TimeExponent = 0.25m;
    public const decimal CostFloor = 0.001m;

    /// <summary>100 times the validate factor times the weighted scores. Null when any score is missing.</summary>
    public static decimal? SQuality(int vGate, decimal? sFunc, decimal? sArch, decimal? sPerf)
    {
        if (sFunc is null || sArch is null || sPerf is null)
        {
            return null;
        }

        var mix = (FuncWeight * sFunc.Value) + (ArchWeight * sArch.Value) + (PerfWeight * sPerf.Value);
        return 100m * vGate * mix;
    }

    /// <summary>Quality per dollar, with a quarter-power of the measured seconds. Null when quality or cost is missing.</summary>
    public static decimal? Efficiency(decimal? quality, decimal? costUsd, long genMs, long cliMs)
    {
        if (quality is null || costUsd is null)
        {
            return null;
        }

        var price = Pow(costUsd.Value + CostFloor, Gamma);
        var seconds = (genMs + cliMs) / 1000m;
        var time = seconds <= 0m ? 1m : Pow(seconds, TimeExponent);
        return quality.Value / (price * time);
    }

    private static decimal Pow(decimal value, decimal exponent)
    {
        return (decimal)Math.Pow((double)value, (double)exponent);
    }
}
