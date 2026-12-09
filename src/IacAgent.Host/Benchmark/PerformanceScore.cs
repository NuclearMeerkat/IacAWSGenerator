using IacAgent.Core;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Benchmark;

/// <summary>Turns decode time plus local tool time into one score. The cap is five minutes for the whole study.</summary>
internal static class PerformanceScore
{
    public const long CapMs = 300_000;

    public static long CliMs(IEnumerable<RunIterationDocument> iterations)
    {
        long sum = 0;
        foreach (var iteration in iterations)
        {
            foreach (var gate in iteration.Gates)
            {
                if (gate.Name is KnownGates.Validate or KnownGates.Checkov)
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

    /// <summary>1 at zero seconds and 0 at five minutes. The time includes every retry. A retry is not a separate penalty.</summary>
    public static decimal SPerf(long genMs, long cliMs)
    {
        var used = ((decimal)genMs + cliMs) / CapMs;
        return used >= 1m ? 0m : 1m - used;
    }
}
