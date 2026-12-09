using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class InfracostUsageTests
{
    [Fact]
    public void TryWrite_Bucket_WritesTheSmallTier()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-usage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), "resource \"aws_s3_bucket\" \"logs\" {}\n");

            Assert.True(InfracostUsage.TryWrite(directory, UsageLoad.Small));

            var usage = File.ReadAllText(Path.Combine(directory, "infracost-usage.yml"));
            var project = File.ReadAllText(Path.Combine(directory, "infracost.yml"));
            Assert.Contains("aws_s3_bucket.logs:", usage, StringComparison.Ordinal);
            Assert.Contains("standard:", usage, StringComparison.Ordinal);
            Assert.Contains("storage_gb: 50", usage, StringComparison.Ordinal);
            Assert.Contains("usage_file: infracost-usage.yml", project, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void TryWrite_MeteredTypeWithoutARow_WritesNothing()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-usage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), "resource \"aws_kinesis_stream\" \"events\" {}\n");

            Assert.False(InfracostUsage.TryWrite(directory, UsageLoad.FromRequirements("""{"usage":"busy"}""")));
            Assert.True(InfracostUsage.IsIncomplete(directory));
            Assert.False(File.Exists(Path.Combine(directory, "infracost.yml")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>The archive keeps earlier runs' Terraform. A type only an old run declared must not decide this run's usage.</summary>
    [Fact]
    public void IsIncomplete_MeteredTypeOnlyInTheRunArchive_IsIgnored()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-usage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), "resource \"aws_s3_bucket\" \"b\" {\n  bucket = \"b\"\n}\n");
            var archive = Directory.CreateDirectory(Path.Combine(directory, ".iacagent", "runs", "old")).FullName;
            File.WriteAllText(Path.Combine(archive, "main.tf"), "resource \"aws_kinesis_stream\" \"s\" {\n  name = \"s\"\n}\n");

            Assert.False(InfracostUsage.IsIncomplete(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Instances are named fn["api"]; a row keyed by the bare name priced three log groups at $0 (measured: $23.79 against $123.15).</summary>
    [Fact]
    public void TryWrite_RepeatedBlock_KeysEveryInstance()
    {
        var yaml = Write("""
            resource "aws_cloudwatch_log_group" "fn" {
              for_each          = toset(["api", "consumer"])
              retention_in_days = 14
            }

            resource "aws_lambda_function" "worker" {
              count = 2
            }

            resource "aws_sqs_queue" "orders" {
              name = "orders"
            }
            """, UsageLoad.Small);

        Assert.Contains("aws_cloudwatch_log_group.fn[*]:", yaml, StringComparison.Ordinal);
        Assert.Contains("aws_lambda_function.worker[*]:", yaml, StringComparison.Ordinal);
        Assert.Contains("aws_sqs_queue.orders:", yaml, StringComparison.Ordinal);
        Assert.DoesNotContain("aws_sqs_queue.orders[*]", yaml, StringComparison.Ordinal);
    }

    /// <summary>About 1 KB of log per request: a million requests is 1 GB, not the tier's 50 GB of object storage.</summary>
    [Fact]
    public void TryWrite_LogsAndTables_ScaleWithRequestsNotObjectStorage()
    {
        var yaml = Write("""
            resource "aws_cloudwatch_log_group" "api" { retention_in_days = 7 }
            resource "aws_dynamodb_table" "notes" { name = "notes" }
            resource "aws_s3_bucket" "photos" { bucket = "photos" }
            """, UsageLoad.Small);

        Assert.Contains("monthly_data_ingested_gb: 1\n", yaml.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("    storage_gb: 1\n", yaml.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("      storage_gb: 50\n", yaml.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("monthly_data_ingested_gb: 0.01\n", Write("resource \"aws_cloudwatch_log_group\" \"a\" {}", UsageLoad.Internal).ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    /// <summary>An iteration that cannot be priced must not leave the gate reading the previous iteration's file.</summary>
    [Fact]
    public void TryWrite_NothingToWrite_RemovesTheEarlierFiles()
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-usage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), "resource \"aws_sqs_queue\" \"q\" {}");
            Assert.True(InfracostUsage.TryWrite(directory, UsageLoad.Small));
            File.WriteAllText(Path.Combine(directory, "main.tf"), "resource \"aws_cloudfront_distribution\" \"cdn\" {}");

            Assert.False(InfracostUsage.TryWrite(directory, UsageLoad.Small));

            Assert.False(File.Exists(Path.Combine(directory, InfracostUsage.UsageFile)));
            Assert.False(File.Exists(Path.Combine(directory, InfracostUsage.ProjectFile)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string Write(string terraform, UsageLoad load)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-usage-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), terraform);
            Assert.True(InfracostUsage.TryWrite(directory, load));
            return File.ReadAllText(Path.Combine(directory, InfracostUsage.UsageFile));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FromRequirements_Busy_UsesTheBusyTier()
    {
        var load = UsageLoad.FromRequirements("""{"usage":"busy"}""");

        Assert.Equal("busy", load.Tier);
        Assert.Equal(50_000_000, load.RequestsPerMonth);
    }
}
