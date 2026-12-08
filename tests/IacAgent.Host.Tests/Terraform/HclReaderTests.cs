using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

/// <summary>
/// The reader understood <c>resource</c>, <c>module</c>, <c>provider</c>, <c>locals</c> and
/// <c>variable</c>, which was all the intent checks needed. Reading somebody else's configuration
/// needs three more: a data source and an output, because declaring one that already exists is a
/// validate error, and the settings block, because its provider pin constrains everything a run adds.
/// </summary>
public sealed class HclReaderTests
{
    [Fact]
    public void Read_DataSource_IsPrefixedSoItCannotCollideWithAResourceType()
    {
        var resources = HclReader.Read("""
            data "aws_caller_identity" "current" {}
            resource "aws_caller_identity" "not_really" {}
            """);

        Assert.Equal("data.aws_caller_identity", resources[0].Type);
        Assert.Equal("current", resources[0].Name);
        Assert.Equal("aws_caller_identity", resources[1].Type);
    }

    [Fact]
    public void Read_Output_KeepsTheNameThatIsTaken()
    {
        var resources = HclReader.Read("""
            output "bucket_name" {
              value = aws_s3_bucket.uploads.id
            }
            """);

        var output = Assert.Single(resources);
        Assert.Equal(HclReader.OutputType, output.Type);
        Assert.Equal("bucket_name", output.Name);
    }

    [Fact]
    public void Read_Settings_KeepsTheVersionAndTheProviderPin()
    {
        var settings = Assert.Single(HclReader.Read("""
            terraform {
              required_version = ">= 1.6.0"
              required_providers {
                aws = {
                  source  = "hashicorp/aws"
                  version = "~> 5.0"
                }
              }
            }
            """));

        Assert.Equal(HclReader.SettingsType, settings.Type);
        Assert.Equal(">= 1.6.0", settings.Attributes["required_version"]);
        Assert.Equal("~> 5.0", settings.Attributes["required_providers.aws.version"]);
        Assert.Equal("hashicorp/aws", settings.Attributes["required_providers.aws.source"]);
    }

    /// <summary>
    /// A labelled nested block used to lose its label, so <c>backend "s3"</c> read as a backend of
    /// no particular kind. The type is the whole point: it says whether the state is reachable.
    /// </summary>
    [Fact]
    public void Read_Backend_KeepsTheLabelAndTheBody()
    {
        var settings = Assert.Single(HclReader.Read("""
            terraform {
              backend "s3" {
                bucket = "tfstate-prod"
                key    = "uploads/terraform.tfstate"
              }
            }
            """));

        Assert.Equal("s3", settings.Attributes["backend"]);
        Assert.Equal("tfstate-prod", settings.Attributes["backend.s3.bucket"]);
    }

    [Fact]
    public void Read_NoBackend_SaysNothingAboutOne()
    {
        var settings = Assert.Single(HclReader.Read("""
            terraform {
              required_version = ">= 1.6.0"
            }
            """));

        Assert.False(settings.Attributes.ContainsKey("backend"));
    }

    [Theory]
    [InlineData("aws_s3_bucket", true)]
    [InlineData("module", true)]
    [InlineData("data.aws_ami", false)]
    [InlineData("provider.aws", false)]
    [InlineData("output", false)]
    [InlineData("terraform", false)]
    public void IsDeclaredResource_CountsOnlyWhatTheConfigurationCreates(string type, bool expected)
    {
        Assert.Equal(expected, HclReader.IsDeclaredResource(type));
    }

    /// <summary>
    /// A heredoc may hold anything, including text that looks like a block. The guard existed for
    /// resources and has to hold for the new keywords too.
    /// </summary>
    [Fact]
    public void Read_KeywordInsideAHeredoc_IsNotABlock()
    {
        var resources = HclReader.Read("""
            resource "aws_iam_policy" "p" {
              policy = <<-EOT
                output "fake" {}
                data "aws_ami" "fake" {}
              EOT
            }
            """);

        Assert.Equal("aws_iam_policy", Assert.Single(resources).Type);
    }
}
