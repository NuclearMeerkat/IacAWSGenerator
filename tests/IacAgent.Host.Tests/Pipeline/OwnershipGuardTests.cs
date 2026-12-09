using IacAgent.Core;
using IacAgent.Host.Pipeline;

namespace IacAgent.Host.Tests.Pipeline;

public sealed class OwnershipGuardTests
{
    private static readonly ExistingConfiguration Existing = new(
        ["vpc.tf", "storage.tf"],
        ["aws_vpc.main", "aws_s3_bucket.uploads"],
        ["aws_s3_bucket.uploads"]);

    /// <summary>
    /// Rewriting somebody's vpc.tf to clear a finding that predates the run is not a fix. The loop
    /// also must not spend its iterations on code it may not touch, so the gate passes for the run's
    /// own purposes while the finding is kept and reported.
    /// </summary>
    [Fact]
    public void Rescope_FindingInAFileTheRunDidNotWrite_BecomesAdvisoryAndThePassStands()
    {
        var results = new[]
        {
            new GateResult("checkov", false, [new GateIssue("vpc.tf", 3, "CKV_AWS_130", "HIGH", "public subnet", true)]),
        };

        var scoped = OwnershipGuard.Rescope(results, Existing);

        Assert.True(scoped.Results[0].Passed);
        Assert.False(scoped.Results[0].Issues[0].IsBlocking);
        Assert.Equal("CKV_AWS_130", Assert.Single(scoped.SetAside).RuleId);
    }

    [Fact]
    public void Rescope_FindingInTheRunsOwnFile_StaysBlocking()
    {
        var results = new[]
        {
            new GateResult("checkov", false, [new GateIssue("main.tf", 1, "CKV_AWS_18", "LOW", "no logging", true)]),
        };

        var scoped = OwnershipGuard.Rescope(results, Existing);

        Assert.False(scoped.Results[0].Passed);
        Assert.True(scoped.Results[0].Issues[0].IsBlocking);
        Assert.Empty(scoped.SetAside);
    }

    /// <summary>A gate failure with no file attached is the run's own problem, not the project's.</summary>
    [Fact]
    public void Rescope_IssueWithNoFile_StaysBlocking()
    {
        var results = new[]
        {
            new GateResult("validate", false, [new GateIssue(string.Empty, null, "terraform-init", "error", "init failed", true)]),
        };

        var scoped = OwnershipGuard.Rescope(results, Existing);

        Assert.False(scoped.Results[0].Passed);
        Assert.Empty(scoped.SetAside);
    }

    [Fact]
    public void Rescope_GreenfieldRun_ChangesNothing()
    {
        var results = new[]
        {
            new GateResult("checkov", false, [new GateIssue("main.tf", 1, "CKV_AWS_18", "LOW", "no logging", true)]),
        };

        var scoped = OwnershipGuard.Rescope(results, ExistingConfiguration.None);

        Assert.Same(results, scoped.Results);
        Assert.Empty(scoped.SetAside);
    }

    [Fact]
    public void Filter_NewFile_IsAllowed()
    {
        InDirectory(directory =>
        {
            var (allowed, refused) = OwnershipGuard.Filter([new GeneratedFile("queue.tf", "x")], Existing, directory);

            Assert.Single(allowed);
            Assert.Empty(refused);
        });
    }

    /// <summary>
    /// "Make the uploads bucket private" is a change to the file that declares it. Refusing every
    /// pre-existing file would make editing impossible, so a file holding a named resource stays
    /// writable.
    /// </summary>
    [Fact]
    public void Filter_FileHoldingANamedResource_IsAllowed()
    {
        InDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "storage.tf"), """resource "aws_s3_bucket" "uploads" {}""");

            var (allowed, refused) = OwnershipGuard.Filter([new GeneratedFile("storage.tf", "x")], Existing, directory);

            Assert.Single(allowed);
            Assert.Empty(refused);
        });
    }

    [Fact]
    public void Filter_FileHoldingNothingTheRequestNamed_IsRefused()
    {
        InDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "vpc.tf"), """resource "aws_vpc" "main" {}""");

            var (allowed, refused) = OwnershipGuard.Filter([new GeneratedFile("vpc.tf", "x")], Existing, directory);

            Assert.Empty(allowed);
            Assert.Equal(["vpc.tf"], refused);
        });
    }

    /// <summary>
    /// The destructive case, and the reason it is checked rather than asked of a prompt. An address
    /// that existed and now does not is a destroy.
    /// </summary>
    [Fact]
    public void Removed_AnExistingAddressIsGone_IsReported()
    {
        InDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "main.tf"), """resource "aws_s3_bucket" "uploads" {}""");

            var removed = OwnershipGuard.Removed(directory, Existing);

            Assert.Equal(["aws_vpc.main"], removed);
            var issue = OwnershipGuard.RemovalIssue(removed)!;
            Assert.False(issue.Passed);
            Assert.Contains("aws_vpc.main", issue.Issues[0].Message, StringComparison.Ordinal);
            Assert.Contains("destroys real infrastructure", issue.Issues[0].Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Removed_EverythingStillDeclared_IsEmpty()
    {
        InDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "all.tf"), """
                resource "aws_vpc" "main" {}
                resource "aws_s3_bucket" "uploads" {}
                """);

            Assert.Empty(OwnershipGuard.Removed(directory, Existing));
            Assert.Null(OwnershipGuard.RemovalIssue([]));
        });
    }

    /// <summary>
    /// Naming is permission, so the rule errs towards missing a name rather than inventing one: a
    /// miss leaves the resource protected and the tool asks, an invention hands out permission
    /// nobody gave.
    /// </summary>
    [Fact]
    public void Named_MatchesTheFullAddressOrTheLabel()
    {
        var addresses = new[] { "aws_s3_bucket.uploads", "aws_vpc.main", "aws_sqs_queue.events" };

        Assert.Equal(["aws_s3_bucket.uploads"], ExistingSnapshot.Named(addresses, "make aws_s3_bucket.uploads private"));
        Assert.Equal(["aws_s3_bucket.uploads"], ExistingSnapshot.Named(addresses, "the uploads bucket needs versioning"));
    }

    /// <summary>
    /// <c>main</c> is both the commonest Terraform label and an ordinary English word, so matching it
    /// would read "use the main region" as permission to change the VPC. Length cannot separate these:
    /// <c>main</c> and <c>logs</c> are the same length and only one means nothing.
    /// </summary>
    [Theory]
    [InlineData("use the main region")]
    [InlineData("keep the default settings")]
    [InlineData("this should be private")]
    public void Named_GenericLabel_IsNotPermission(string prompt)
    {
        Assert.Empty(ExistingSnapshot.Named(["aws_vpc.main", "aws_kms_key.default", "aws_s3_bucket.this"], prompt));
    }

    [Fact]
    public void Named_LabelInsideAnotherWord_DoesNotCount()
    {
        Assert.Empty(ExistingSnapshot.Named(["aws_sqs_queue.events"], "write an eventstore"));
        Assert.Single(ExistingSnapshot.Named(["aws_sqs_queue.events"], "drain the events queue"));
    }

    private static void InDirectory(Action<string> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
