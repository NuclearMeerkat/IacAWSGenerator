using IacAgent.Core;
using IacAgent.Host.Benchmark;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class IntentExpectTests
{
    [Fact]
    public void Load_LegacyGroup_StaysATypeCheck()
    {
        var task = Load("""[["aws_lambda_function"], ["aws_apigatewayv2_api", "aws_api_gateway_rest_api"]]""");

        Assert.Equal(2, task.Count);
        Assert.Equal("aws_apigatewayv2_api,aws_api_gateway_rest_api", task[1].Label);
    }

    [Fact]
    public void Load_AttributeCheck_ReadsMinAndGlob()
    {
        var task = Load("""[{ "types": "aws_lambda_function", "min": 2, "attr": { "runtime": "python3.*" } }]""");

        Assert.Equal("aws_lambda_function>=2[runtime=python3.*]", Assert.Single(task).Label);
    }

    [Fact]
    public void Load_Any_PassesWhenOneClauseMatches()
    {
        var task = Load("""
            [{ "any": [
              { "types": ["aws_s3_bucket_versioning"], "attr": { "versioning_configuration.status": "Enabled" } },
              { "types": ["aws_s3_bucket"], "attr": { "versioning.enabled": "true" } }
            ]}]
            """);
        TerraformResource[] versioned = [new("aws_s3_bucket", "logs", new Dictionary<string, string> { ["versioning.enabled"] = "true" })];

        Assert.True(Assert.Single(task).IsMet(versioned));
    }

    [Theory]
    [InlineData("""{ "types": ["aws_s3_bucket"], "name": "logs" }""", "unknown field")]
    [InlineData("""{ "types": ["aws_s3_bucket"], "min": 0 }""", "min")]
    [InlineData("""{ "any": [] }""", "any")]
    [InlineData("""{ "types": ["aws_s3_bucket"], "weight": 0 }""", "weight")]
    [InlineData("""{ "link": "not-a-link" }""", "known relationship")]
    [InlineData("""{ "pointsAt": { "from": "aws_sqs_queue", "via": "name", "to": "aws_lambda_function", "name": "x" } }""", "unknown field")]
    public void Load_BadCheck_Throws(string check, string fragment)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Load("[" + check + "]"));

        Assert.Contains(fragment, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SIntent_SmokeSuite_ScoresTheOrderServiceAndRejectsAHelloApi()
    {
        var expect = BenchmarkSuite.Load(File.ReadAllText(Suite("smoke-suite.json"))).Tasks[0].Expect;
        var order = IntentSource.From([new GeneratedFile("main.tf", OrderService), new GeneratedFile("api.py", Handler)]);

        Assert.Equal(1m, FunctionalScore.SIntent(expect, order));
        Assert.Equal(2m / 23m, FunctionalScore.SIntent(expect, IntentSource.From([new GeneratedFile("main.tf", HelloApi)])));
    }

    [Fact]
    public void IsMet_EarlierIngressBlock_StillMatches()
    {
        var check = Assert.Single(Load("""[{ "types": ["aws_security_group"], "attr": { "ingress.from_port": "22" } }]"""));
        var resources = HclReader.Read("""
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
            """);

        Assert.True(check.IsMet(resources));
    }

    [Fact]
    public void AttributesMatch_ExactPatternAgainstAListItem_Matches()
    {
        var check = Assert.Single(Load("""[{ "types": ["aws_security_group"], "attr": { "ingress.cidr_blocks": "0.0.0.0/0" } }]"""));
        var resources = HclReader.Read("""
            resource "aws_security_group" "web" {
              ingress {
                cidr_blocks = ["10.0.0.0/8", "0.0.0.0/0"]
              }
            }
            """);

        Assert.True(check.IsMet(resources));
    }

    [Theory]
    [InlineData("a*b", "abb", true)]
    [InlineData("*-uploads", "app-uploads-uploads", true)]
    [InlineData("orders", "my-orders", false)]
    [InlineData("orders", "orders", true)]
    [InlineData("python3.*", "python3.12", true)]
    public void IsMatch_TailLiteralRepeats_StillMatches(string pattern, string value, bool expected)
    {
        Assert.Equal(expected, AttributeGlob.IsMatch(pattern, value));
    }

    [Fact]
    public void AttributesMatch_MapAttribute_MatchesANestedKey()
    {
        var check = Assert.Single(Load("""[{ "types": ["aws_s3_bucket"], "attr": { "tags.Name": "uploads" } }]"""));
        var resources = HclReader.Read("""
            resource "aws_s3_bucket" "manifests" {
              tags = {
                Name = "uploads"
              }
            }
            """);

        Assert.True(check.IsMet(resources));
    }

    [Fact]
    public void SIntent_InterpolatedBucket_DoesNotPassTheReceiptCheck()
    {
        var expect = BenchmarkSuite.Load(File.ReadAllText(Suite("smoke-suite.json"))).Tasks[0].Expect;
        var terraform = OrderService.Replace("local.bucket_name", "\"order-receipts-${data.aws_caller_identity.current.account_id}\"", StringComparison.Ordinal);
        var source = IntentSource.From([new GeneratedFile("main.tf", terraform), new GeneratedFile("api.py", Handler)]);
        var receipt = expect!.Single(check => check.Link == "receipt");

        Assert.False(receipt.IsMet(source));
    }

    [Fact]
    public void IsMet_PolicyFromAPolicyDocument_FollowsTheDataBlockToTheTable()
    {
        var check = Assert.Single(Load(TablePolicyPointer));
        var resources = HclReader.Read("""
            resource "aws_dynamodb_table" "notes" {
              name = "notes"
            }
            data "aws_iam_policy_document" "lambda" {
              statement {
                actions   = ["logs:PutLogEvents"]
                resources = ["*"]
              }
              statement {
                actions   = ["dynamodb:GetItem"]
                resources = [aws_dynamodb_table.notes.arn]
              }
            }
            resource "aws_iam_role_policy" "lambda" {
              policy = data.aws_iam_policy_document.lambda.json
            }
            """);

        Assert.True(check.IsMet(resources));
    }

    [Fact]
    public void IsMet_PolicyDocumentNotUsedByThePolicy_DoesNotCount()
    {
        var check = Assert.Single(Load(TablePolicyPointer));
        var resources = HclReader.Read("""
            resource "aws_dynamodb_table" "notes" {
              name = "notes"
            }
            data "aws_iam_policy_document" "unused" {
              statement {
                resources = [aws_dynamodb_table.notes.arn]
              }
            }
            data "aws_iam_policy_document" "lambda" {
              statement {
                resources = ["*"]
              }
            }
            resource "aws_iam_role_policy" "lambda" {
              policy = data.aws_iam_policy_document.lambda.json
            }
            """);

        Assert.False(check.IsMet(resources));
    }

    [Fact]
    public void IsMet_PolicyNamingTwoTables_ReachesTheSecondOne()
    {
        var check = Assert.Single(Load("""[{ "pointsAt": { "from": "aws_iam_role_policy", "via": "policy", "to": "aws_dynamodb_table", "toAttr": { "name": "orders" } } }]"""));
        var resources = HclReader.Read("""
            resource "aws_dynamodb_table" "notes" {
              name = "notes"
            }
            resource "aws_dynamodb_table" "orders" {
              name = "orders"
            }
            resource "aws_iam_role_policy" "lambda" {
              policy = jsonencode({ Statement = [{ Resource = [aws_dynamodb_table.notes.arn, aws_dynamodb_table.orders.arn] }] })
            }
            """);

        Assert.True(check.IsMet(resources));
    }

    private const string TablePolicyPointer = """[{ "pointsAt": { "from": ["aws_iam_role_policy", "aws_iam_policy"], "via": "policy", "to": "aws_dynamodb_table" } }]""";

    private static IReadOnlyList<IntentCheck> Load(string expect)
    {
        var suite = BenchmarkSuite.Load($$"""
            {
              "name": "expect",
              "repeat": 1,
              "profiles": ["solo"],
              "models": [{ "strong": "m" }],
              "temperatures": [0],
              "security": ["baseline"],
              "tasks": [{ "id": "task", "prompt": "prompt", "expect": {{expect}} }]
            }
            """);
        return suite.Tasks[0].Expect ?? [];
    }

    private static string Suite(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "benchmarks", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find benchmarks/{name}.");
    }

    private const string OrderService = """
        provider "aws" {
          region = var.region
        }

        variable "region" {
          default = "eu-central-1"
        }

        locals {
          queue_name  = "orders"
          table_name  = "orders"
          bucket_name = "order-receipts"
        }

        resource "aws_api_gateway_rest_api" "orders" {
          name = "orders"
        }

        resource "aws_api_gateway_resource" "orders" {
          parent_id = aws_api_gateway_rest_api.orders.root_resource_id
          path_part = "orders"
        }

        resource "aws_api_gateway_resource" "count" {
          parent_id = aws_api_gateway_resource.orders.id
          path_part = "count"
        }

        resource "aws_api_gateway_resource" "item" {
          parent_id = aws_api_gateway_resource.orders.id
          path_part = "{id}"
        }

        resource "aws_api_gateway_method" "post_orders" {
          resource_id = aws_api_gateway_resource.orders.id
          http_method = "POST"
        }

        resource "aws_api_gateway_method" "get_orders" {
          resource_id = aws_api_gateway_resource.orders.id
          http_method = "GET"
        }

        resource "aws_api_gateway_method" "get_count" {
          resource_id = aws_api_gateway_resource.count.id
          http_method = "GET"
        }

        resource "aws_api_gateway_method" "get_item" {
          resource_id = aws_api_gateway_resource.item.id
          http_method = "GET"
        }

        resource "aws_api_gateway_integration" "api" {
          uri = aws_lambda_function.api.invoke_arn
        }

        resource "aws_lambda_function" "api" {
          runtime = "python3.12"
        }

        resource "aws_lambda_function" "worker" {
          runtime = "python3.12"
        }

        resource "aws_sqs_queue" "orders" {
          name = local.queue_name
        }

        resource "aws_lambda_event_source_mapping" "orders" {
          event_source_arn = aws_sqs_queue.orders.arn
          function_name    = aws_lambda_function.worker.arn
        }

        resource "aws_dynamodb_table" "orders" {
          name     = local.table_name
          hash_key = "id"
        }

        resource "aws_s3_bucket" "receipts" {
          bucket = local.bucket_name
        }
        """;

    private const string Handler = """
        def post(event):
            productId = event["productId"]
            quantity = event["quantity"]
            page = event.get("page", 1)
            limit = event.get("limit", 20)
            sqs.send_message(QueueUrl="orders", MessageBody=json.dumps({"id": productId, "status": "NEW"}))
            s3.put_object(Bucket="order-receipts", Body=json.dumps({"receipt": True}))
        """;

    private const string HelloApi = """
        resource "aws_lambda_function" "hello" { runtime = "nodejs20.x" }
        resource "aws_apigatewayv2_api" "hello" {}
        """;
}
