using System.Globalization;
using System.Text;
using System.Text.Json;

using IacAgent.Host.Terraform;

namespace IacAgent.Host.Benchmark;

/// <summary>A qualitative load, mapped to the numbers Infracost wants.</summary>
internal sealed record UsageLoad(string Tier, int RequestsPerMonth, int StorageGb)
{
    public static UsageLoad Small { get; } = new("small", 1_000_000, 50);

    public static UsageLoad Internal { get; } = new("internal", 10_000, 1);

    public static UsageLoad Busy { get; } = new("busy", 50_000_000, 500);

    /// <summary>Reads <c>usage</c> from requirements JSON. Anything else is the middle tier.</summary>
    public static UsageLoad FromRequirements(string? requirements)
    {
        return FromTier(ReadTier(requirements)) ?? Small;
    }

    /// <summary>The tier with this name, or null when there is none.</summary>
    public static UsageLoad? FromTier(string? tier)
    {
        return tier switch
        {
            "internal" => Internal,
            "small" => Small,
            "busy" => Busy,
            _ => null,
        };
    }

    private static string? ReadTier(string? requirements)
    {
        if (string.IsNullOrWhiteSpace(requirements))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(requirements);
            if (document.RootElement.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.String)
            {
                return usage.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}

/// <summary>Writes the Infracost project file that points a scan at a generated usage file.</summary>
internal static class InfracostUsage
{
    public const string ProjectFile = "infracost.yml";
    public const string UsageFile = "infracost-usage.yml";

    /// <summary>
    /// Types whose price is mostly usage. A type in this set with no row below means the run has no
    /// monthly figure: pricing the others and leaving this one at zero would understate the bill.
    /// </summary>
    private static readonly HashSet<string> Metered =
    [
        "aws_lambda_function",
        "aws_api_gateway_rest_api",
        "aws_apigatewayv2_api",
        "aws_sqs_queue",
        "aws_dynamodb_table",
        "aws_s3_bucket",
        "aws_cloudwatch_log_group",
        "aws_kinesis_stream",
    ];

    /// <summary>Writes both files when every metered type has a row. Returns false when one does not.</summary>
    public static bool TryWrite(string directory, UsageLoad load)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(load);
        var resources = Declared(directory);
        var missing = resources
            .Select(resource => resource.Type)
            .Where(type => Metered.Contains(type) && !HasRow(type))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (missing.Count > 0)
        {
            return false;
        }

        var metered = resources.Where(resource => Metered.Contains(resource.Type)).ToList();
        if (metered.Count == 0)
        {
            return true;
        }

        File.WriteAllText(Path.Combine(directory, UsageFile), UsageYaml(metered, load));
        File.WriteAllText(Path.Combine(directory, ProjectFile), ProjectYaml());
        return true;
    }

    /// <summary>True when a metered type in the directory has no load-table row.</summary>
    public static bool IsIncomplete(string directory)
    {
        return Declared(directory).Any(resource => Metered.Contains(resource.Type) && !HasRow(resource.Type));
    }

    private static bool HasRow(string type)
    {
        return type is "aws_lambda_function"
            or "aws_api_gateway_rest_api"
            or "aws_apigatewayv2_api"
            or "aws_sqs_queue"
            or "aws_dynamodb_table"
            or "aws_s3_bucket"
            or "aws_cloudwatch_log_group";
    }

    private static readonly string[] SkippedFolders = [".terraform", ".iacagent"];

    private static bool InSkippedFolder(string directory, string file)
    {
        var folders = Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return folders.SkipLast(1).Any(folder => SkippedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase));
    }

    private static List<TerraformResource> Declared(string directory)
    {
        var resources = new List<TerraformResource>();
        if (!Directory.Exists(directory))
        {
            return resources;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.tf", SearchOption.AllDirectories))
        {
            // .iacagent/runs keeps earlier runs' Terraform; counting it would ask for usage rows the
            // current configuration does not need.
            if (InSkippedFolder(directory, file))
            {
                continue;
            }

            try
            {
                resources.AddRange(HclReader.Read(File.ReadAllText(file)).Where(resource => HclReader.IsDeclaredResource(resource.Type)));
            }
            catch (IOException)
            {
            }
        }

        return resources;
    }

    private static string ProjectYaml()
    {
        return """
            version: "0.3"
            projects:
              - path: .
                usage_file: infracost-usage.yml
            """;
    }

    private static string UsageYaml(IReadOnlyList<TerraformResource> resources, UsageLoad load)
    {
        var builder = new StringBuilder();
        builder.AppendLine("version: \"0.1\"");
        builder.AppendLine("resource_usage:");
        foreach (var resource in resources)
        {
            builder.Append("  ").Append(resource.Type).Append('.').Append(resource.Name).AppendLine(":");
            AppendRow(builder, resource.Type, load);
        }

        return builder.ToString();
    }

    private static void AppendRow(StringBuilder builder, string type, UsageLoad load)
    {
        var requests = load.RequestsPerMonth.ToString(CultureInfo.InvariantCulture);
        var storage = load.StorageGb.ToString(CultureInfo.InvariantCulture);
        switch (type)
        {
            case "aws_lambda_function":
                builder.Append("    monthly_requests: ").AppendLine(requests);
                builder.AppendLine("    request_duration_ms: 200");
                break;
            case "aws_api_gateway_rest_api":
            case "aws_apigatewayv2_api":
            case "aws_sqs_queue":
                builder.Append("    monthly_requests: ").AppendLine(requests);
                break;
            case "aws_dynamodb_table":
                builder.Append("    monthly_write_request_units: ").AppendLine(requests);
                builder.Append("    monthly_read_request_units: ").AppendLine(requests);
                builder.Append("    storage_gb: ").AppendLine(storage);
                break;
            case "aws_s3_bucket":
                builder.AppendLine("    standard:");
                builder.Append("      storage_gb: ").AppendLine(storage);
                break;
            case "aws_cloudwatch_log_group":
                builder.Append("    monthly_data_ingested_gb: ").AppendLine(storage);
                builder.Append("    storage_gb: ").AppendLine(storage);
                break;
        }
    }
}
