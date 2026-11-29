using System.Reflection;
using System.Text.Json;

namespace IacAgent.Host.Benchmark;

/// <summary>Maps a Checkov id to a heavy or light penalty. The file is Prisma's published table; the overrides correct grades that contradict the finding.</summary>
internal static class CheckovSeverityCatalog
{
    /// <summary>Grades the published table gets wrong for this project. True is the heavy bucket.</summary>
    private static readonly Dictionary<string, bool> Overrides = new(StringComparer.Ordinal)
    {
        ["CKV_AWS_24"] = true,
        ["CKV_AWS_25"] = true,
        ["CKV_AWS_69"] = true,
        ["CKV_AWS_107"] = true,
        ["CKV_AWS_108"] = true,
        ["CKV_AWS_17"] = true,
        ["CKV_AWS_277"] = true,
        ["CKV_AWS_28"] = false,
        ["CKV_AWS_272"] = false,
        ["CKV_AWS_88"] = false,
        ["CKV_AWS_163"] = false,
    };

    private static readonly Dictionary<string, bool> HighById = Load();

    /// <summary>Critical and high count as heavy. Medium, low, info, and an id missing from the table count as light.</summary>
    public static bool IsHigh(string checkId)
    {
        return HighById.TryGetValue(checkId, out var high) && high;
    }

    public static SeverityCounts Count(IEnumerable<string> checkIds)
    {
        var high = 0;
        var low = 0;
        foreach (var checkId in checkIds)
        {
            if (IsHigh(checkId))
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

    private static Dictionary<string, bool> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("IacAgent.Host.Benchmark.checkov_severity_mappings.json")
            ?? throw new InvalidOperationException("The Checkov severity map is missing from the assembly.");
        using var document = JsonDocument.Parse(stream);
        var map = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.GetProperty("mappings").EnumerateObject())
        {
            map[entry.Name] = IsPublishedHigh(entry.Value.GetString());
        }

        foreach (var (id, high) in Overrides)
        {
            map[id] = high;
        }

        return map;
    }

    private static bool IsPublishedHigh(string? severity)
    {
        return severity is "CRITICAL" or "HIGH";
    }
}
