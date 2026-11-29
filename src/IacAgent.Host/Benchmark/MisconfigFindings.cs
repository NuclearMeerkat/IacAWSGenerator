using System.Text.Json;

namespace IacAgent.Host.Benchmark;

/// <summary>Reads failed check ids and severities from scanner JSON.</summary>
internal static class MisconfigFindings
{
    public static IReadOnlyList<string>? CheckovIds(string output)
    {
        try
        {
            using var document = JsonDocument.Parse(ExtractJson(output));
            var ids = new List<string>();
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var report in document.RootElement.EnumerateArray())
                {
                    ReadCheckov(report, ids);
                }
            }
            else
            {
                ReadCheckov(document.RootElement, ids);
            }

            return ids;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IReadOnlyList<string>? TrivySeverities(string output)
    {
        try
        {
            using var document = JsonDocument.Parse(ExtractJson(output));
            var severities = new List<string>();
            if (!document.RootElement.TryGetProperty("Results", out var results) || results.ValueKind != JsonValueKind.Array)
            {
                return severities;
            }

            foreach (var result in results.EnumerateArray())
            {
                if (!result.TryGetProperty("Misconfigurations", out var findings) || findings.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var finding in findings.EnumerateArray())
                {
                    if (IsPassing(finding))
                    {
                        continue;
                    }

                    severities.Add(ReadString(finding, "Severity") ?? "UNKNOWN");
                }
            }

            return severities;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static SeverityCounts CountTrivy(IEnumerable<string> severities)
    {
        var high = 0;
        var low = 0;
        foreach (var severity in severities)
        {
            if (severity is "CRITICAL" or "HIGH")
            {
                high++;
            }
            else
            {
                low++;
            }
        }

        return new SeverityCounts(high, low);
    }

    private static void ReadCheckov(JsonElement report, List<string> ids)
    {
        if (!report.TryGetProperty("results", out var results) || !results.TryGetProperty("failed_checks", out var checks) || checks.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var check in checks.EnumerateArray())
        {
            var id = ReadString(check, "check_id");
            if (!string.IsNullOrWhiteSpace(id))
            {
                ids.Add(id);
            }
        }
    }

    private static bool IsPassing(JsonElement finding)
    {
        return ReadString(finding, "Status") is "PASS";
    }

    private static string? ReadString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static string ExtractJson(string output)
    {
        var trimmed = output.Trim().TrimStart('\uFEFF');
        var objectStart = trimmed.IndexOf('{');
        var arrayStart = trimmed.IndexOf('[');
        var start = objectStart < 0 ? arrayStart : arrayStart < 0 ? objectStart : Math.Min(objectStart, arrayStart);
        if (start < 0)
        {
            throw new JsonException("Scanner output did not contain JSON.");
        }

        return trimmed[start..];
    }
}
