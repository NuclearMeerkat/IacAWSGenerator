using IacAgent.Core;
using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class SeparatingSuiteTests
{
    [Fact]
    public void SIntent_CompleteOrderDesk_ScoresOne()
    {
        var expect = Load("order-desk");

        Assert.Equal(18m, expect.Sum(check => check.Weight));
        Assert.Equal(1m, FunctionalScore.SIntent(expect, Source(Complete)));
    }

    [Fact]
    public void SIntent_HelloApi_ScoresNothing()
    {
        var expect = Load("order-desk");
        var source = Source("""
            resource "aws_lambda_function" "hello" { runtime = "nodejs20.x" }
            resource "aws_apigatewayv2_api" "hello" {}
            """);

        Assert.Equal(0m, FunctionalScore.SIntent(expect, source));
    }

    [Fact]
    public void SIntent_RightShapeWrongRuntime_ScoresBelowTheRightRuntime()
    {
        var expect = Load("order-desk");
        var rightRuntime = FunctionalScore.SIntent(expect, Source(Partial("python3.12")));
        var wrongRuntime = FunctionalScore.SIntent(expect, Source(Partial("python3.11")));

        Assert.Equal(9m / 18m, rightRuntime);
        Assert.Equal(6m / 18m, wrongRuntime);
        Assert.True(wrongRuntime < rightRuntime);
    }

    [Fact]
    public void SIntent_DroppedBucket_FailsTheSurvivalCheck()
    {
        var expect = Load("keep-logs");
        var kept = Source("""
            resource "aws_s3_bucket" "logs" { bucket = "existing-logs" }
            resource "aws_sqs_queue" "orders" { name = "orders" }
            """);
        var replaced = Source("""
            resource "aws_sqs_queue" "orders" { name = "orders" }
            """);

        Assert.Equal(1m, FunctionalScore.SIntent(expect, kept));
        Assert.Equal(0.5m, FunctionalScore.SIntent(expect, replaced));
    }

    private static IReadOnlyList<IntentCheck> Load(string id)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "benchmarks", "separating-suite.json");
            if (File.Exists(candidate))
            {
                return BenchmarkSuite.Load(File.ReadAllText(candidate)).Tasks.Single(task => task.Id == id).Expect ?? [];
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find benchmarks/separating-suite.json.");
    }

    private static IntentSource Source(string terraform)
    {
        return IntentSource.From([new GeneratedFile("main.tf", terraform)]);
    }

    private static string Partial(string runtime)
    {
        return $$"""
            provider "aws" { region = "eu-central-1" }
            resource "aws_api_gateway_rest_api" "orders" {}
            resource "aws_api_gateway_resource" "orders" {
              parent_id = aws_api_gateway_rest_api.orders.root_resource_id
              path_part = "orders"
            }
            resource "aws_api_gateway_resource" "item" {
              parent_id = aws_api_gateway_resource.orders.id
              path_part = "{id}"
            }
            resource "aws_api_gateway_method" "post_orders" {
              resource_id = aws_api_gateway_resource.orders.id
              http_method = "POST"
            }
            resource "aws_api_gateway_method" "get_item" {
              resource_id = aws_api_gateway_resource.item.id
              http_method = "GET"
            }
            resource "aws_api_gateway_integration" "api" { uri = aws_lambda_function.api.invoke_arn }
            resource "aws_lambda_function" "api" { runtime = "{{runtime}}" }
            """;
    }

    private const string Complete = """
        provider "aws" { region = "eu-central-1" }

        resource "aws_api_gateway_rest_api" "orders" {}

        resource "aws_api_gateway_resource" "orders" {
          parent_id = aws_api_gateway_rest_api.orders.root_resource_id
          path_part = "orders"
        }

        resource "aws_api_gateway_resource" "item" {
          parent_id = aws_api_gateway_resource.orders.id
          path_part = "{id}"
        }

        resource "aws_api_gateway_method" "post_orders" {
          resource_id = aws_api_gateway_resource.orders.id
          http_method = "POST"
        }

        resource "aws_api_gateway_method" "get_item" {
          resource_id = aws_api_gateway_resource.item.id
          http_method = "GET"
        }

        resource "aws_api_gateway_integration" "api" { uri = aws_lambda_function.api.invoke_arn }

        resource "aws_lambda_function" "api" { runtime = "python3.12" }

        resource "aws_sqs_queue" "orders" {
          name                       = "orders"
          visibility_timeout_seconds = 30
        }

        resource "aws_dynamodb_table" "orders" {
          name         = "orders"
          hash_key     = "orderId"
          billing_mode = "PAY_PER_REQUEST"
        }

        resource "aws_s3_bucket" "slips" { bucket = "order-slips" }

        resource "aws_s3_bucket_server_side_encryption_configuration" "slips" {}
        """;
}
