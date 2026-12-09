using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Benchmark;

/// <summary>
/// monthlyFixedUsd is the standing charge from a scan with no usage file; it is what the 7 December
/// baseline recorded and its meaning must not change under the same name. The load figure is a
/// separate column. Neither scan may write into the result folder.
/// </summary>
public sealed class MonthlyCostScanTests
{
    private const string Lambda = """resource "aws_lambda_function" "api" { function_name = "api" }""";
    private const string Report = """{"totalMonthlyCost":"3.5"}""";

    [Fact]
    public async Task FixedScan_SeesNoUsageFile_EvenWhenTheFolderHasOne()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), Lambda);
            File.WriteAllText(Path.Combine(directory, InfracostUsage.ProjectFile), "stray");
            var infracost = new RecordingInfracost();

            await new MisconfigScanner(infracost).MonthlyFixedUsdAsync(directory, CancellationToken.None);

            Assert.False(infracost.SawProjectFile);
            Assert.True(infracost.SawTerraform);
        });
    }

    [Fact]
    public async Task LoadScan_PricesWithAUsageFile()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), Lambda);
            var infracost = new RecordingInfracost();

            var cost = await new MisconfigScanner(infracost).MonthlyLoadUsdAsync(directory, UsageLoad.Small, CancellationToken.None);

            Assert.True(infracost.SawProjectFile);
            Assert.Equal(3.5m, cost);
        });
    }

    /// <summary>The task states its load; the scan must price at that load, not at a fixed one.</summary>
    [Fact]
    public async Task LoadScan_PricesAtTheTasksLoad()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), Lambda);
            var infracost = new RecordingInfracost();

            await new MisconfigScanner(infracost).MonthlyLoadUsdAsync(directory, UsageLoad.Busy, CancellationToken.None);

            Assert.Contains("50000000", infracost.UsageFile, StringComparison.Ordinal);
        });
    }

    /// <summary>A metered type with no load-table row would price at zero, so there is no figure at all.</summary>
    [Fact]
    public async Task LoadScan_MeteredTypeWithNoRow_IsEmptyAndRunsNothing()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), """resource "aws_kinesis_stream" "s" { name = "s" }""");
            var infracost = new RecordingInfracost();

            var cost = await new MisconfigScanner(infracost).MonthlyLoadUsdAsync(directory, UsageLoad.Small, CancellationToken.None);

            Assert.Null(cost);
            Assert.Equal(0, infracost.Calls);
        });
    }

    [Fact]
    public async Task BothScans_LeaveTheResultFolderAsTheyFoundIt()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), Lambda);
            var before = Directory.EnumerateFileSystemEntries(directory, "*", SearchOption.AllDirectories).Order().ToList();
            var scanner = new MisconfigScanner(new RecordingInfracost());

            await scanner.MonthlyFixedUsdAsync(directory, CancellationToken.None);
            await scanner.MonthlyLoadUsdAsync(directory, UsageLoad.Small, CancellationToken.None);

            Assert.Equal(before, Directory.EnumerateFileSystemEntries(directory, "*", SearchOption.AllDirectories).Order().ToList());
        });
    }

    /// <summary>
    /// The workspace holds Infracost files for the cost gate. Publishing them overwrote a user's own
    /// infracost.yml in an existing project.
    /// </summary>
    [Fact]
    public async Task Publish_DoesNotCopyInfracostFilesOverTheUsersOwn()
    {
        await InDirectory(async workspace =>
        {
            await InDirectory(async output =>
            {
                File.WriteAllText(Path.Combine(workspace, "run.json"), """{"runId":"r1","files":["main.tf"]}""");
                File.WriteAllText(Path.Combine(workspace, "main.tf"), Lambda);
                File.WriteAllText(Path.Combine(workspace, InfracostUsage.ProjectFile), "generated");
                File.WriteAllText(Path.Combine(workspace, InfracostUsage.UsageFile), "generated");
                File.WriteAllText(Path.Combine(output, InfracostUsage.ProjectFile), "mine");

                RunWorkspace.Publish(workspace, output);

                Assert.Equal("mine", await File.ReadAllTextAsync(Path.Combine(output, InfracostUsage.ProjectFile)));
                Assert.False(File.Exists(Path.Combine(output, InfracostUsage.UsageFile)));
                Assert.True(File.Exists(Path.Combine(output, "main.tf")));
            });
        });
    }

    /// <summary>Trivy, unlike Checkov, descends into hidden folders; the run archive would be scored twice.</summary>
    [Fact]
    public async Task Trivy_SkipsTheRunArchive()
    {
        var runner = new RecordingInfracost();

        await new MisconfigScanner(runner).TrivyAsync(Path.GetTempPath(), CancellationToken.None);

        var skip = runner.Arguments.IndexOf("--skip-dirs");
        Assert.True(skip >= 0);
        Assert.Equal(".iacagent", runner.Arguments[skip + 1]);
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-cost-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class RecordingInfracost : IProcessRunner
    {
        public int Calls { get; private set; }

        public bool SawProjectFile { get; private set; }

        public bool SawTerraform { get; private set; }

        public List<string> Arguments { get; } = [];

        public string UsageFile { get; private set; } = string.Empty;

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
        {
            Calls++;
            Arguments.AddRange(arguments);
            var usage = Path.Combine(workingDirectory, InfracostUsage.UsageFile);
            UsageFile = File.Exists(usage) ? File.ReadAllText(usage) : string.Empty;
            SawProjectFile = File.Exists(Path.Combine(workingDirectory, InfracostUsage.ProjectFile));
            SawTerraform = File.Exists(Path.Combine(workingDirectory, "main.tf"));
            return Task.FromResult(new ProcessResult(0, Report, string.Empty));
        }
    }
}
