using IacAgent.Core;
using IacAgent.Host.Pipeline;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

/// <summary>
/// The streamed lines below are the real shape, captured from
/// <c>terraform plan -refresh=false -json</c> on 9 December 2026.
/// </summary>
public sealed class PlanCheckTests
{
    private const string State = """{"version":4,"resources":[]}""";

    /// <summary>
    /// A data source makes Terraform exit non-zero after it has already reported the changes
    /// correctly, and on failure no plan file is written at all. Reading the stream rather than a
    /// saved plan is what keeps the destroys visible in exactly those configurations.
    /// </summary>
    [Fact]
    public async Task RunAsync_DataSourceFailedAfterPlanning_StillReportsTheDestroy()
    {
        var output = string.Join('\n',
            """{"@level":"info","type":"planned_change","change":{"resource":{"addr":"aws_sqs_queue.events"},"action":"delete"}}""",
            """{"@level":"info","type":"planned_change","change":{"resource":{"addr":"aws_s3_bucket.uploads"},"action":"create"}}""",
            """{"@level":"info","type":"change_summary","changes":{"add":1,"remove":1}}""",
            """{"@level":"error","type":"diagnostic","diagnostic":{"summary":"reading STS Caller Identity"}}""");

        var outcome = await Run(output, exitCode: 1);

        Assert.True(outcome.Ran);
        Assert.Equal(["aws_sqs_queue.events"], outcome.Destroyed);
        Assert.Empty(outcome.Replaced);
        Assert.True(outcome.Destroys);
    }

    /// <summary>
    /// The capability a plan buys over a text comparison: an immutable attribute changed, and which
    /// attributes force a replacement is not in the published provider schema either.
    /// </summary>
    [Fact]
    public async Task RunAsync_Replacement_IsDestruction()
    {
        var output = """{"type":"planned_change","change":{"resource":{"addr":"aws_s3_bucket.uploads"},"action":"replace"}}""";

        var outcome = await Run(output, exitCode: 0);

        Assert.Equal(["aws_s3_bucket.uploads"], outcome.Replaced);
        Assert.True(outcome.Destroys);
    }

    [Fact]
    public async Task RunAsync_OnlyAdditions_DestroysNothing()
    {
        var output = """{"type":"planned_change","change":{"resource":{"addr":"aws_sns_topic.alerts"},"action":"create"}}""";

        var outcome = await Run(output, exitCode: 0);

        Assert.True(outcome.Ran);
        Assert.False(outcome.Destroys);
    }

    /// <summary>
    /// "Nothing would be destroyed" and "this could not be checked" must not read the same, so a
    /// plan that produced nothing is reported as unavailable rather than clean.
    /// </summary>
    [Fact]
    public async Task RunAsync_PlanProducedNothing_IsUnavailableNotClean()
    {
        var outcome = await Run(string.Empty, exitCode: 1);

        Assert.False(outcome.Ran);
        Assert.False(outcome.Destroys);
    }

    /// <summary>
    /// A delete appears in a plan because something is in state, which is to say it was really
    /// applied. With no state there is nothing to destroy and the plan is not worth the seconds.
    /// </summary>
    [Fact]
    public async Task RunAsync_NoState_DoesNotRunTerraformAtAll()
    {
        await InDirectory(async directory =>
        {
            var terraform = new FakeTerraform(string.Empty, 0);

            var outcome = await PlanCheck.RunAsync(terraform, directory, CancellationToken.None);

            Assert.False(outcome.Ran);
            Assert.Empty(terraform.Commands);
        });
    }

    /// <summary>
    /// The override file lets a plan run without credentials. It must not survive the call: a gate
    /// run must never see it, and it must never be published.
    /// </summary>
    [Fact]
    public async Task RunAsync_OverrideFile_IsGoneAfterwards()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "terraform.tfstate"), State);
            var terraform = new FakeTerraform(string.Empty, 0);

            await PlanCheck.RunAsync(terraform, directory, CancellationToken.None);

            Assert.False(File.Exists(Path.Combine(directory, "iacagent_plan_override.tf")));
            Assert.True(terraform.SawOverride, "the override must exist while terraform runs");
        });
    }

    [Fact]
    public async Task RunAsync_TerraformMissing_IsUnavailableWithoutThrowing()
    {
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "terraform.tfstate"), State);

            var outcome = await PlanCheck.RunAsync(new MissingTerraform(), directory, CancellationToken.None);

            Assert.False(outcome.Ran);
        });
    }

    /// <summary>
    /// Naming a resource authorises changing it, never destroying it, so a plan-detected destroy
    /// blocks regardless and the developer is told to find a change that keeps the resource.
    /// </summary>
    [Fact]
    public void PlanIssue_Destruction_Blocks()
    {
        var issue = OwnershipGuard.PlanIssue(new PlanOutcome(["aws_sqs_queue.events"], ["aws_s3_bucket.uploads"], true))!;

        Assert.False(issue.Passed);
        Assert.Contains("destroy aws_sqs_queue.events", issue.Issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("replace aws_s3_bucket.uploads", issue.Issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("keeps them as they are", issue.Issues[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PlanIssue_NothingDestroyed_IsNoIssue()
    {
        Assert.Null(OwnershipGuard.PlanIssue(PlanOutcome.Unavailable));
        Assert.Null(OwnershipGuard.PlanIssue(new PlanOutcome([], [], true)));
    }

    private static async Task<PlanOutcome> Run(string output, int exitCode)
    {
        PlanOutcome outcome = PlanOutcome.Unavailable;
        await InDirectory(async directory =>
        {
            File.WriteAllText(Path.Combine(directory, "terraform.tfstate"), State);
            outcome = await PlanCheck.RunAsync(new FakeTerraform(output, exitCode), directory, CancellationToken.None);
        });
        return outcome;
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-plan-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class FakeTerraform(string output, int exitCode) : IProcessRunner
    {
        public List<string> Commands { get; } = [];

        public bool SawOverride { get; private set; }

        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            Commands.Add(string.Join(' ', arguments));
            SawOverride = File.Exists(Path.Combine(workingDirectory, "iacagent_plan_override.tf"));
            return Task.FromResult(new ProcessResult(exitCode, output, string.Empty));
        }
    }

    private sealed class MissingTerraform : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("terraform was not found on PATH.");
        }
    }
}
