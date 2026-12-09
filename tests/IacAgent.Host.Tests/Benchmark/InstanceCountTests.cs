using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class InstanceCountTests
{
    [Theory]
    [InlineData("count = 3", 3)]
    [InlineData("count = 0", 0)]
    [InlineData("count = var.instances", 1)]
    [InlineData("for_each = toset([\"api\", \"consumer\", \"reader\"])", 3)]
    [InlineData("for_each = [\"a\", \"b\"]", 2)]
    [InlineData("for_each = {\n    api      = \"x\"\n    consumer = \"y\"\n  }", 2)]
    [InlineData("for_each = var.functions", 1)]
    [InlineData("name = \"one\"", 1)]
    public void Of_LiteralCollections_CountTheirItems(string line, int expected)
    {
        Assert.Equal(expected, InstanceCount.Of(Single(line)));
    }

    /// <summary>The usual style: the names live in a local, and the block repeats over toset(local.x).</summary>
    [Fact]
    public void Of_SetOfALocalList_CountsTheList()
    {
        var resource = TerraformResourceInventory.Read([new GeneratedFile("main.tf", """
            locals {
              functions = ["api", "consumer", "reader"]
            }

            resource "aws_cloudwatch_log_group" "lambda" {
              for_each = toset(local.functions)
            }
            """)]).Single(item => item.Type == "aws_cloudwatch_log_group");

        Assert.Equal(3, InstanceCount.Of(resource));
    }

    private static TerraformResource Single(string line)
    {
        return TerraformResourceInventory.Read([new GeneratedFile("main.tf", $$"""
            resource "aws_cloudwatch_log_group" "lambda" {
              {{line}}
            }
            """)]).Single(item => item.Type == "aws_cloudwatch_log_group");
    }
}
