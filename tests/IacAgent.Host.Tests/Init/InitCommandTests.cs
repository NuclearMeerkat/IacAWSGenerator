using IacAgent.Core;
using IacAgent.Host.Init;

namespace IacAgent.Host.Tests.Init;

public sealed class InitCommandTests
{
    [Fact]
    public async Task RunAsync_EmptyDirectory_WritesTheStoreAndReportsNoProject()
    {
        await InDirectory(async directory =>
        {
            var report = await Run(directory);

            Assert.Null(report.Project);
            Assert.Empty(report.Candidates);
            Assert.False(report.Cancelled);
            Assert.True(File.Exists(Path.Combine(directory, ".iacagent", "context", "project.json")));
        });
    }

    [Fact]
    public async Task RunAsync_ExistingConfiguration_ReportsWhatItHolds()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", Brownfield);
            Write(directory, "iam.tf", """resource "aws_iam_role" "reader" {}""");

            var project = (await Run(directory)).Project!;

            Assert.Equal(2, project.FileCount);
            Assert.Equal(3, project.ResourceCount);
            Assert.Equal(2, project.VariableCount);
            Assert.Equal(1, project.OutputCount);
            Assert.Equal(1, project.DataSourceCount);
            Assert.Equal("~> 5.0", project.AwsProviderVersion);
            Assert.Equal("s3", project.Backend);
        });
    }

    /// <summary>
    /// A module stands in for the resources it creates, so it counts towards the size of a
    /// configuration — but it is reported on its own line, and counting it twice reads as a bug.
    /// </summary>
    [Fact]
    public async Task RunAsync_Module_IsNotAlsoCountedAsAResource()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", Brownfield);

            var project = (await Run(directory)).Project!;

            Assert.Equal(2, project.ResourceCount);
            Assert.Single(project.Modules);
            Assert.DoesNotContain("module", project.ResourceTypes.Keys);
        });
    }

    [Fact]
    public async Task RunAsync_ExistingConfiguration_SaysWhatWillMatterLater()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", Brownfield);

            var kinds = (await Run(directory)).Notes.Select(note => note.Kind).ToList();

            Assert.Contains("backend", kinds);
            Assert.Contains("provider", kinds);
            Assert.Contains("module", kinds);
        });
    }

    [Fact]
    public async Task RunAsync_NoProviderPin_SaysTheVersionIsNotFixed()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");

            var note = Assert.Single((await Run(directory)).Notes, note => note.Kind == "provider");

            Assert.Contains("No AWS provider version is pinned", note.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task RunAsync_SeveralProjects_AsksAndTakesTheAnswer()
    {
        await InDirectory(async directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_sqs_queue" "s" {}""");
            var interaction = new ScriptedInteraction("2");

            var report = await Run(directory, interaction);

            Assert.Single(interaction.Questions);
            Assert.Contains("more than one", interaction.Questions[0], StringComparison.Ordinal);
            Assert.EndsWith("staging", report.Project!.Directory, StringComparison.Ordinal);
            Assert.Contains("aws_sqs_queue", report.Project.ResourceTypes.Keys);
        });
    }

    /// <summary>
    /// Writing into the wrong environment is not a recoverable mistake, so an unanswered question
    /// leaves the directory alone rather than falling back to a guess.
    /// </summary>
    [Fact]
    public async Task RunAsync_SeveralProjectsAndNoAnswer_WritesNothing()
    {
        await InDirectory(async directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_sqs_queue" "s" {}""");

            var report = await Run(directory, new ScriptedInteraction([null]));

            Assert.True(report.Cancelled);
            Assert.Null(report.Written);
            Assert.False(Directory.Exists(Path.Combine(directory, ".iacagent")));
        });
    }

    [Fact]
    public async Task RunAsync_SeveralProjectsUnderAutoApprove_TakesTheFirstAndAsksNothing()
    {
        await InDirectory(async directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_sqs_queue" "s" {}""");
            var interaction = new ScriptedInteraction();

            var report = await Run(directory, interaction, autoApprove: true);

            Assert.Empty(interaction.Questions);
            Assert.False(report.Cancelled);
            Assert.EndsWith("prod", report.Project!.Directory, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// The root module is declared state. Re-running init refreshes the cache around it but must not
    /// silently move the project to a different environment.
    /// </summary>
    [Fact]
    public async Task RunAsync_SecondRun_KeepsTheChosenRootModuleAndAsksAgainForNothing()
    {
        await InDirectory(async directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_sqs_queue" "s" {}""");
            await Run(directory, new ScriptedInteraction("2"));

            await Run(directory, new ScriptedInteraction("1"));

            Assert.Contains("\"rootModule\": \"staging\"", await ProjectJsonText(directory), StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task RunAsync_Reset_DiscardsTheChosenRootModule()
    {
        await InDirectory(async directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_sqs_queue" "s" {}""");
            await Run(directory, new ScriptedInteraction("2"));

            await Run(directory, new ScriptedInteraction("1"), reset: true);

            Assert.Contains("\"rootModule\": \"prod\"", await ProjectJsonText(directory), StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// The <c>.tf</c> files are the truth; everything derived from them is a cache. The hash is how a
    /// later run notices somebody edited a file by hand.
    /// </summary>
    [Fact]
    public async Task RunAsync_EditedTerraform_ChangesTheHash()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");
            await Run(directory);
            var before = await ProjectJsonText(directory);

            Write(directory, "main.tf", """resource "aws_s3_bucket" "renamed" {}""");
            await Run(directory);

            Assert.NotEqual(before, await ProjectJsonText(directory));
        });
    }

    /// <summary>Init describes. It never edits Terraform and never contacts a backend.</summary>
    [Fact]
    public async Task RunAsync_LeavesEveryTerraformFileUntouched()
    {
        await InDirectory(async directory =>
        {
            Write(directory, "main.tf", Brownfield);
            var before = await File.ReadAllTextAsync(Path.Combine(directory, "main.tf"));

            await Run(directory);

            Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(directory, "main.tf")));
        });
    }

    private const string Brownfield = """
        terraform {
          required_version = ">= 1.6.0"
          required_providers {
            aws = {
              source  = "hashicorp/aws"
              version = "~> 5.0"
            }
          }
          backend "s3" {
            bucket = "tfstate-prod"
          }
        }

        provider "aws" {
          region = var.region
        }

        variable "region" {}

        variable "project" {
          default = "inbox"
        }

        module "vpc" {
          source  = "terraform-aws-modules/vpc/aws"
          version = "5.1.2"
        }

        data "aws_caller_identity" "current" {}

        resource "aws_s3_bucket" "uploads" {}

        resource "aws_sqs_queue" "events" {}

        output "bucket_name" {
          value = aws_s3_bucket.uploads.id
        }
        """;

    private static Task<InitReport> Run(
        string directory,
        IUserInteraction? interaction = null,
        bool reset = false,
        bool autoApprove = false)
    {
        var command = new InitCommand(interaction ?? new ScriptedInteraction(), []);
        return command.RunAsync(directory, reset, autoApprove, CancellationToken.None);
    }

    private static Task<string> ProjectJsonText(string directory)
    {
        return File.ReadAllTextAsync(Path.Combine(directory, ".iacagent", "context", "project.json"));
    }

    private static void Write(string directory, string name, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), content);
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class ScriptedInteraction(params string?[] answers) : IUserInteraction
    {
        private readonly Queue<string?> _answers = new(answers);

        public List<string> Questions { get; } = [];

        public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
        {
            Questions.Add(question);
            return Task.FromResult(_answers.Count == 0 ? null : _answers.Dequeue());
        }
    }
}
