using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

public sealed class ConfigurationReaderTests
{
    [Fact]
    public void Read_EmptyDirectory_ReturnsNull()
    {
        InDirectory(directory => Assert.Null(ConfigurationReader.Read(directory)));
    }

    [Fact]
    public void Read_MissingDirectory_ReturnsNull()
    {
        Assert.Null(ConfigurationReader.Read(Path.Combine(Path.GetTempPath(), "iacagent-not-here-" + Guid.NewGuid().ToString("N"))));
    }

    /// <summary>
    /// Terraform concatenates every <c>.tf</c> file in a directory into one namespace, so the reader
    /// does the same. There is nothing to link across files, which is why a resource declared in
    /// <c>iam.tf</c> is simply part of the same configuration.
    /// </summary>
    [Fact]
    public void Read_SeveralFiles_ReadsThemAsOneConfiguration()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");
            Write(directory, "iam.tf", """resource "aws_iam_role" "reader" {}""");

            var project = ConfigurationReader.Read(directory)!;

            Assert.Equal(["iam.tf", "main.tf"], project.Files);
            Assert.Equal(2, project.ResourceCount);
            Assert.Contains("aws_s3_bucket.uploads", project.Addresses);
            Assert.Contains("aws_iam_role.reader", project.Addresses);
        });
    }

    [Fact]
    public void Read_Settings_ReportsTheConstraintsThatBindNewCode()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """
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
                """);

            var project = ConfigurationReader.Read(directory)!;

            Assert.Equal(">= 1.6.0", project.RequiredVersion);
            Assert.Equal("~> 5.0", project.AwsProviderVersion);
            Assert.Equal("s3", project.Backend);
            Assert.Equal(0, project.ResourceCount);
        });
    }

    [Fact]
    public void Read_NoSettingsBlock_LeavesTheConstraintsUnknown()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");

            var project = ConfigurationReader.Read(directory)!;

            Assert.Null(project.RequiredVersion);
            Assert.Null(project.AwsProviderVersion);
            Assert.Null(project.Backend);
        });
    }

    [Fact]
    public void Read_Module_IsRecordedWithItsSourceAndVersion()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """
                module "vpc" {
                  source  = "terraform-aws-modules/vpc/aws"
                  version = "5.1.2"
                }
                """);

            var module = Assert.Single(ConfigurationReader.Read(directory)!.Modules);

            Assert.Equal("vpc", module.Name);
            Assert.Equal("terraform-aws-modules/vpc/aws", module.Source);
            Assert.Equal("5.1.2", module.Version);
        });
    }

    [Fact]
    public void Read_StateAndLockFile_AreReported()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");
            Write(directory, "terraform.tfstate", "{}");
            Write(directory, ".terraform.lock.hcl", string.Empty);

            var project = ConfigurationReader.Read(directory)!;

            Assert.True(project.HasState);
            Assert.True(project.Initialised);
        });
    }

    /// <summary>
    /// Several root modules under one path is the case to ask about rather than guess at: picking the
    /// wrong one writes into the wrong environment.
    /// </summary>
    [Fact]
    public void FindConfigurations_SeveralRootModules_ReturnsEachOne()
    {
        InDirectory(directory =>
        {
            Write(Path.Combine(directory, "prod"), "main.tf", """resource "aws_s3_bucket" "p" {}""");
            Write(Path.Combine(directory, "staging"), "main.tf", """resource "aws_s3_bucket" "s" {}""");

            var found = ConfigurationReader.FindConfigurations(directory);

            Assert.Equal(2, found.Count);
            Assert.DoesNotContain(Path.GetFullPath(directory), found);
        });
    }

    [Fact]
    public void FindConfigurations_SkipsToolAndProviderDirectories()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");
            Write(Path.Combine(directory, ".terraform", "modules", "vpc"), "main.tf", "resource \"aws_vpc\" \"v\" {}");
            Write(Path.Combine(directory, ".iacagent", "runs", "r1"), "main.tf", "resource \"aws_vpc\" \"v\" {}");

            Assert.Equal([Path.GetFullPath(directory)], ConfigurationReader.FindConfigurations(directory));
        });
    }

    /// <summary>
    /// Only an address the request named may be changed. Everything else is reported and left alone,
    /// so a name that is not in the configuration must not silently become permission.
    /// </summary>
    [Fact]
    public void Snapshot_NamedAddresses_AreKeptOnlyWhenTheyExist()
    {
        InDirectory(directory =>
        {
            Write(directory, "main.tf", """
                resource "aws_s3_bucket" "uploads" {}
                resource "aws_vpc" "main" {}
                """);
            var project = ConfigurationReader.Read(directory);

            var snapshot = ConfigurationReader.Snapshot(project, ["aws_s3_bucket.uploads", "aws_sqs_queue.ghost"]);

            Assert.Equal(["aws_s3_bucket.uploads"], snapshot.Named);
            Assert.Contains("aws_vpc.main", snapshot.Resources);
            Assert.False(snapshot.IsEmpty);
        });
    }

    [Fact]
    public void Snapshot_NoProject_IsEmptyAndOwnsEverything()
    {
        var snapshot = ConfigurationReader.Snapshot(null, []);

        Assert.True(snapshot.IsEmpty);
        Assert.True(snapshot.Owns("main.tf"));
    }

    /// <summary>
    /// The snapshot is frozen at run start, so a file written during the run is absent from it and
    /// stays owned. Without this a greenfield run would ask permission to edit its own output.
    /// </summary>
    [Fact]
    public void Snapshot_FileWrittenDuringTheRun_StaysOwned()
    {
        InDirectory(directory =>
        {
            Write(directory, "vpc.tf", """resource "aws_vpc" "main" {}""");
            var snapshot = ConfigurationReader.Snapshot(ConfigurationReader.Read(directory), []);

            Write(directory, "main.tf", """resource "aws_s3_bucket" "uploads" {}""");

            Assert.True(snapshot.Owns("main.tf"));
            Assert.False(snapshot.Owns("vpc.tf"));
        });
    }

    private static void Write(string directory, string name, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), content);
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
