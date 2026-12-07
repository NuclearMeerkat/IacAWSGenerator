using System.Globalization;
using System.Text.Json;

namespace IacAgent.Host.Benchmark;

/// <summary>
/// Reads the monthly total from <c>infracost scan --json</c>. The scan runs without a usage file, so
/// the figure covers only charges that follow from the configuration itself — a NAT gateway, an RDS
/// instance, provisioned capacity. Everything metered per request or per gigabyte reads as zero,
/// because no load has been declared.
/// </summary>
internal static class MonthlyCostReader
{
    public static decimal? FixedUsd(string output)
    {
        try
        {
            using var document = JsonDocument.Parse(ExtractJson(output));
            var root = document.RootElement;
            return ReadCost(root, "totalMonthlyCost")
                ?? (root.TryGetProperty("summary", out var summary) ? ReadCost(summary, "total_monthly_cost") : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static decimal? ReadCost(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property))
        {
            return null;
        }

        var text = property.ValueKind == JsonValueKind.String ? property.GetString() : property.ToString();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static string ExtractJson(string output)
    {
        var trimmed = output.Trim().TrimStart('﻿');
        var start = trimmed.IndexOf('{', StringComparison.Ordinal);
        if (start < 0)
        {
            throw new JsonException("Infracost output did not contain JSON.");
        }

        return trimmed[start..];
    }
}
