using System.Reflection;
using System.Text.Json;

namespace IacAgent.Host.Benchmark;

/// <summary>Maps a Checkov id to a grade. The file is Prisma's published table; the overrides correct grades that contradict the finding.</summary>
internal static class CheckovSeverityCatalog
{
    /// <summary>Grades the published table gets wrong for this project.</summary>
    private static readonly Dictionary<string, FindingSeverity> Overrides = new(StringComparer.Ordinal)
    {
        ["CKV_AWS_24"] = FindingSeverity.High,
        ["CKV_AWS_25"] = FindingSeverity.High,
        ["CKV_AWS_69"] = FindingSeverity.High,
        ["CKV_AWS_107"] = FindingSeverity.High,
        ["CKV_AWS_108"] = FindingSeverity.High,
        ["CKV_AWS_17"] = FindingSeverity.High,
        ["CKV_AWS_277"] = FindingSeverity.High,
        ["CKV_AWS_28"] = FindingSeverity.Medium,
        ["CKV_AWS_272"] = FindingSeverity.Medium,
        ["CKV_AWS_88"] = FindingSeverity.Medium,
        ["CKV_AWS_163"] = FindingSeverity.Medium,
    };

    private static readonly Dictionary<string, FindingSeverity> GradeById = Load();

    /// <summary>The grade used for the penalty. An id missing from the table is <see cref="FindingSeverity.Low"/>.</summary>
    public static FindingSeverity Grade(string checkId)
    {
        return GradeById.TryGetValue(checkId, out var grade) ? grade : FindingSeverity.Low;
    }

    public static SeverityCounts Count(IEnumerable<string> checkIds)
    {
        var critical = 0;
        var high = 0;
        var medium = 0;
        var low = 0;
        foreach (var checkId in checkIds)
        {
            switch (Grade(checkId))
            {
                case FindingSeverity.Critical:
                    critical++;
                    break;
                case FindingSeverity.High:
                    high++;
                    break;
                case FindingSeverity.Medium:
                    medium++;
                    break;
                default:
                    low++;
                    break;
            }
        }

        return new SeverityCounts(critical, high, medium, low);
    }

    private static Dictionary<string, FindingSeverity> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("IacAgent.Host.Benchmark.checkov_severity_mappings.json")
            ?? throw new InvalidOperationException("The Checkov severity map is missing from the assembly.");
        using var document = JsonDocument.Parse(stream);
        var map = new Dictionary<string, FindingSeverity>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.GetProperty("mappings").EnumerateObject())
        {
            map[entry.Name] = Parse(entry.Value.GetString());
        }

        foreach (var (id, grade) in Overrides)
        {
            map[id] = grade;
        }

        return map;
    }

    private static FindingSeverity Parse(string? severity)
    {
        return severity switch
        {
            "CRITICAL" => FindingSeverity.Critical,
            "HIGH" => FindingSeverity.High,
            "MEDIUM" => FindingSeverity.Medium,
            _ => FindingSeverity.Low,
        };
    }
}
