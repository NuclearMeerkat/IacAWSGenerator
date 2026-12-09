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

    [Fact]
    public void FromRequirements_Busy_UsesTheBusyTier()
    {
        var load = UsageLoad.FromRequirements("""{"usage":"busy"}""");

        Assert.Equal("busy", load.Tier);
        Assert.Equal(50_000_000, load.RequestsPerMonth);
    }
}
