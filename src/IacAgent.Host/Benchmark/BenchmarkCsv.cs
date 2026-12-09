using System.Globalization;
using System.Text;

namespace IacAgent.Host.Benchmark;

internal static class BenchmarkCsv
{
    public static string Format(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine(
            "prompt,task,arm,profile,gated,tools,strongModel,cheapModel,temperature,security,maxRetries,repeat,outcome,iterations," +
            "inputTokens,outputTokens,cost,duration,resourceCount,blockingIssues,advisoryIssues," +
            "firstBlocking,peakBlocking,intentMet,missingGroups," +
            "sFunc,sArch,sTrivy," +
            "ckvCritical,ckvHigh,ckvMedium,ckvLow,trivyCritical,trivyHigh,trivyMedium,trivyLow," +
            "tGenMs,tCliMs,monthlyFixedUsd,usage,monthlyLoadUsd,sPerf,sQuality,e,error");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(',', row.Select(Quote)));
        }

        return builder.ToString();
    }

    private static string Quote(string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
