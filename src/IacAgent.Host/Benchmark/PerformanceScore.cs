using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>Turns decode time plus local tool time into one score. The cap is five minutes for the whole study.</summary>
internal static class PerformanceScore
{
    public const long CapMs = 300_000;
    public const decimal TimeWeight = 0.75m;
    public const decimal CycleWeight = 0.25m;

    public static long CliMs(IEnumerable<RunIterationDocument> iterations)
    {
        long sum = 0;
        foreach (var iteration in iterations)
        {
            foreach (var gate in iteration.Gates)
            {
                if (gate.Name is "validate" or "checkov")
                {
                    sum += gate.DurationMs;
                }
            }
        }

        return sum;
    }

    public static long GenMs(IEnumerable<RunIterationDocument> iterations)
    {
        long sum = 0;
        foreach (var iteration in iterations)
        {
            sum += iteration.Tokens.DecodeMs;
        }

        return sum;
    }

    /// <summary>Linear time term plus the cycle term. Null when the run never reached a cycle.</summary>
    public static decimal? SPerf(long genMs, long cliMs, int cycles)
    {
        if (cycles <= 0)
        {
            return null;
        }

        var used = (decimal)(genMs + cliMs) / CapMs;
        var time = used >= 1m ? 0m : 1m - used;
        return (TimeWeight * time) + (CycleWeight * (1m / cycles));
    }
}
