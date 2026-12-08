using IacAgent.Core;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

public sealed class TerraformResourceInventoryTests
{
    [Fact]
    public void Count_IgnoresCommentsAndDataBlocks()
    {
        var files = new[]
        {
            new GeneratedFile("main.tf", """
                resource "aws_s3_bucket" "logs" {}
                # resource "aws_vpc" "commented" {}
                // resource "aws_subnet" "line" {}
                /*
                resource "aws_kms_key" "block" {}
                */
                data "aws_ami" "ubuntu" {}
                resource "aws_lambda_function" "hello" {}
                """),
            new GeneratedFile("lambda.py", "resource \"aws_s3_bucket\" \"ignored\" {}"),
        };

        var inventory = TerraformResourceInventory.Count(files);

        Assert.Equal(2, inventory.Count);
        Assert.Equal(1, inventory.Types["aws_s3_bucket"]);
        Assert.Equal(1, inventory.Types["aws_lambda_function"]);
        Assert.False(inventory.Types.ContainsKey("aws_vpc"));
        Assert.False(inventory.Types.ContainsKey("aws_ami"));
    }

    /// <summary>
    /// The line feeds <c>AgentContext.OtherFiles</c>, whose whole purpose is "use these names, do not
    /// recreate them". A data source belongs there for the same reason a resource does: declaring a
    /// second one is duplicated work at best. It was absent only because the reader could not see
    /// <c>data</c> blocks.
    /// </summary>
    [Fact]
    public void Describe_ListsResourcesAndDataSourcesAndSkipsComments()
    {
        var file = new GeneratedFile("variables.tf", """
            resource "aws_s3_bucket" "data" {}
            # resource "aws_vpc" "commented" {}
            data "aws_ami" "ubuntu" {}
            resource "aws_iam_role" "reader" {}
            """);

        Assert.Equal(
            "variables.tf: aws_s3_bucket.data, data.aws_ami.ubuntu, aws_iam_role.reader",
            TerraformResourceInventory.Describe(file));
        Assert.Equal("lambda.py", TerraformResourceInventory.Describe(new GeneratedFile("lambda.py", "resource \"aws_s3_bucket\" \"ignored\" {}")));
    }

    [Fact]
    public void Count_IncludesModuleBlocks()
    {
        var files = new[]
        {
            new GeneratedFile("main.tf", """
                module "vpc" {
                  source = "terraform-aws-modules/vpc/aws"
                }
                # module "commented" {}
                resource "aws_s3_bucket" "logs" {}
                """),
        };

        var inventory = TerraformResourceInventory.Count(files);

        Assert.Equal(2, inventory.Count);
        Assert.Equal(1, inventory.Types["module"]);
        Assert.Equal(1, inventory.Types["aws_s3_bucket"]);
        Assert.Contains("module.vpc", TerraformResourceInventory.Describe(files[0]), StringComparison.Ordinal);
    }

    [Fact]
    public void Count_ArnGlobInAString_KeepsTheResourcesAfterIt()
    {
        var files = new[]
        {
            new GeneratedFile("main.tf", """
                resource "aws_iam_policy" "consumer" {
                  policy = jsonencode({
                    Statement = [{
                      Resource = "${aws_s3_bucket.order_receipts.arn}/*"
                    }]
                  })
                }

                resource "aws_lambda_function" "api" {
                  runtime = "python3.12"
                }

                resource "aws_lambda_permission" "api" {
                  source_arn = "${aws_api_gateway_rest_api.orders.execution_arn}/*/*"
                }

                resource "aws_sqs_queue" "orders" {
                  name = "orders"
                }
                """),
        };

        var inventory = TerraformResourceInventory.Count(files);

        Assert.Equal(4, inventory.Count);
        Assert.Equal(1, inventory.Types["aws_lambda_function"]);
        Assert.Equal(1, inventory.Types["aws_sqs_queue"]);
        Assert.Equal(1, inventory.Types["aws_lambda_permission"]);
    }

    [Fact]
    public void Read_CapturesLiteralAttributesAndSkipsHeredocBodies()
    {
        var file = new GeneratedFile("main.tf", """
            resource "aws_lambda_function" "api" {
              runtime = "python3.12"
              source  = <<-PY
              resource "aws_vpc" "inside" {}
              PY
            }

            resource "aws_s3_bucket" "receipts" {
              bucket = "order-receipts-${data.aws_caller_identity.current.account_id}"
            }

            resource "aws_s3_bucket_versioning" "receipts" {
              versioning_configuration {
                status = "Enabled"
              }
            }

            resource "aws_dynamodb_table" "orders" {
              name = "orders"
              point_in_time_recovery {
                enabled = true
              }
            }
            """);

        var resources = TerraformResourceInventory.Read([file]);

        Assert.DoesNotContain(resources, resource => resource.Type == "aws_vpc");
        Assert.Equal("python3.12", resources.Single(resource => resource.Name == "api").Attributes["runtime"]);
        Assert.StartsWith("order-receipts-", resources.Single(resource => resource.Type == "aws_s3_bucket").Attributes["bucket"], StringComparison.Ordinal);
        Assert.Equal("Enabled", resources.Single(resource => resource.Type == "aws_s3_bucket_versioning").Attributes["versioning_configuration.status"]);
        Assert.Equal("orders", resources.Single(resource => resource.Type == "aws_dynamodb_table").Attributes["name"]);
        Assert.Equal("true", resources.Single(resource => resource.Type == "aws_dynamodb_table").Attributes["point_in_time_recovery.enabled"]);
    }

    [Fact]
    public void Read_ResolvesLocalAndVariableLiterals()
    {
        var file = new GeneratedFile("main.tf", """
            variable "region" {
              default = "eu-central-1"
            }

            locals {
              queue_name = "orders"
            }

            provider "aws" {
              region = var.region
            }

            resource "aws_sqs_queue" "orders" {
              name = local.queue_name
            }
            """);

        var resources = TerraformResourceInventory.Read([file]);
        var inventory = TerraformResourceInventory.Count([file]);

        Assert.Equal("orders", resources.Single(resource => resource.Type == "aws_sqs_queue").Attributes["name"]);
        Assert.Equal("eu-central-1", resources.Single(resource => resource.Type == "provider.aws").Attributes["region"]);
        Assert.Equal(1, inventory.Count);
        Assert.False(inventory.Types.ContainsKey("provider.aws"));
    }

    [Fact]
    public void Read_TwoAttributeBlocks_KeepsBoth()
    {
        var resources = TerraformResourceInventory.Read([new GeneratedFile("main.tf", """
            resource "aws_dynamodb_table" "uploads" {
              attribute {
                name = "id"
                type = "S"
              }
              attribute {
                name = "createdAt"
                type = "S"
              }
            }
            """)]);
        var attributes = Assert.Single(resources).Attributes;

        Assert.Equal("id", attributes["attribute.name"]);
        Assert.Equal("createdAt", attributes["attribute[1].name"]);
    }

    [Fact]
    public void Read_TwoIngressBlocks_KeepsBoth()
    {
        var resources = TerraformResourceInventory.Read([new GeneratedFile("main.tf", """
            resource "aws_security_group" "web" {
              ingress {
                from_port = 22
                to_port = 22
              }
              ingress {
                from_port = 443
                to_port = 443
              }
            }
            """)]);
        var attributes = Assert.Single(resources).Attributes;

        Assert.Equal("22", attributes["ingress.from_port"]);
        Assert.Equal("443", attributes["ingress[1].from_port"]);
    }

    [Fact]
    public void ReadValue_ListAttribute_KeepsTheItems()
    {
        var resources = TerraformResourceInventory.Read([new GeneratedFile("main.tf", """
            resource "aws_security_group" "web" {
              ingress {
                cidr_blocks = ["0.0.0.0/0"]
              }
            }
            """)]);

        Assert.Equal("""["0.0.0.0/0"]""", Assert.Single(resources).Attributes["ingress.cidr_blocks"]);
    }
}
