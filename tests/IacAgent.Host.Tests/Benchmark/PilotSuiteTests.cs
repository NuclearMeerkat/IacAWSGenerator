using IacAgent.Core;
using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

/// <summary>
/// Each expect list in benchmarks/pilot-suite.json is checked against a hand-written correct design,
/// written the way a model writes Terraform (jsonencode policies, references rather than literals), and
/// against designs that miss one requirement. A list that scores a correct design below 1, or a wrong
/// one at 1, would measure the list instead of the arms.
/// </summary>
public sealed class PilotSuiteTests
{
    [Fact]
    public void Load_TasksCarryTheLoadReadFromThePrompt()
    {
        var suite = LoadSuite();

        Assert.Equal("internal", suite.Tasks.Single(task => task.Id == "team-notes").Usage.Tier);
        Assert.Equal("small", suite.Tasks.Single(task => task.Id == "order-pipeline").Usage.Tier);
        Assert.Equal("small", suite.Tasks.Single(task => task.Id == "photo-app").Usage.Tier);
        Assert.Equal(36, suite.Tasks.Count * suite.Arms.Count * suite.Temperatures.Count);
    }

    [Fact]
    public void Load_PointerMinBelowOne_IsAnError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => BenchmarkSuite.Load("""
            {"name":"x","repeat":1,"profiles":["solo"],"models":[{"strong":"m"}],"temperatures":[0.2],"security":["baseline"],
             "tasks":[{"id":"t","prompt":"p","expect":[{"pointsAt":{"from":"aws_lambda_function","via":"role","to":"aws_iam_role","min":0}}]}]}
            """));

        Assert.Contains("min", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownUsage_IsAnError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => BenchmarkSuite.Load("""
            {"name":"x","repeat":1,"profiles":["solo"],"models":[{"strong":"m"}],"temperatures":[0.2],"security":["baseline"],
             "tasks":[{"id":"t","prompt":"p","usage":"huge"}]}
            """));

        Assert.Contains("usage", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TeamNotes_CompleteDesign_ScoresOne()
    {
        Assert.Equal(1m, Score("team-notes", TeamNotes));
    }

    [Theory]
    [InlineData("protocol_type = \"HTTP\"", "protocol_type = \"WEBSOCKET\"")]
    [InlineData("\"POST /notes\"", "\"POST /note\"")]
    [InlineData("hash_key     = \"noteId\"", "hash_key     = \"id\"")]
    [InlineData("retention_in_days = 7", "retention_in_days = 30")]
    [InlineData("Resource = aws_dynamodb_table.notes.arn", "Resource = \"*\"")]
    public void TeamNotes_OneRequirementMissed_ScoresBelowOne(string right, string wrong)
    {
        Assert.Contains(right, TeamNotes, StringComparison.Ordinal);
        Assert.True(Score("team-notes", TeamNotes.Replace(right, wrong, StringComparison.Ordinal)) < 1m);
    }

    [Fact]
    public void OrderPipeline_CompleteDesign_ScoresOne()
    {
        Assert.Equal(1m, Score("order-pipeline", OrderPipeline, Consumer));
    }

    [Theory]
    [InlineData("name = \"orders-dlq\"", "name = \"orders-failed\"")]
    [InlineData("deadLetterTargetArn = aws_sqs_queue.dlq.arn", "deadLetterTargetArn = \"arn:aws:sqs:eu-central-1:1:dlq\"")]
    [InlineData("hash_key     = \"orderId\"", "hash_key     = \"id\"")]
    [InlineData("bucket = \"order-receipts\"", "bucket = \"receipts\"")]
    [InlineData("event_source_arn = aws_sqs_queue.orders.arn", "event_source_arn = aws_sqs_queue.dlq.arn")]
    public void OrderPipeline_OneRequirementMissed_ScoresBelowOne(string right, string wrong)
    {
        Assert.Contains(right, OrderPipeline, StringComparison.Ordinal);
        Assert.True(Score("order-pipeline", OrderPipeline.Replace(right, wrong, StringComparison.Ordinal), Consumer) < 1m);
    }

    /// <summary>"Each Lambda has its own IAM role": three functions on one role must not pass.</summary>
    [Fact]
    public void OrderPipeline_OneSharedRole_ScoresBelowOne()
    {
        var shared = OrderPipeline
            .Replace("role = aws_iam_role.consumer.arn", "role = aws_iam_role.api.arn", StringComparison.Ordinal)
            .Replace("role = aws_iam_role.reader.arn", "role = aws_iam_role.api.arn", StringComparison.Ordinal);

        Assert.True(Score("order-pipeline", shared, Consumer) < 1m);
    }

    /// <summary>
    /// The same design in the other common style: roles and log groups as one block each, repeated
    /// with for_each over a local list. Counting blocks instead of instances would fail it.
    /// </summary>
    [Fact]
    public void OrderPipeline_ForEachStyle_ScoresOne()
    {
        Assert.Equal(1m, Score("order-pipeline", ForEachStyle(OrderPipeline), Consumer));
    }

    /// <summary>Provider 5 also writes the dead-letter link as its own resource.</summary>
    [Fact]
    public void OrderPipeline_SeparateRedrivePolicyResource_ScoresOne()
    {
        var separate = OrderPipeline.Replace("""
              redrive_policy = jsonencode({
                deadLetterTargetArn = aws_sqs_queue.dlq.arn
                maxReceiveCount     = 3
              })
            """, string.Empty, StringComparison.Ordinal) + """

            resource "aws_sqs_queue_redrive_policy" "orders" {
              queue_url = aws_sqs_queue.orders.id
              redrive_policy = jsonencode({
                deadLetterTargetArn = aws_sqs_queue.dlq.arn
                maxReceiveCount     = 3
              })
            }
            """;

        Assert.DoesNotContain("redrive_policy = jsonencode", separate[..separate.IndexOf("aws_sqs_queue_redrive_policy", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Equal(1m, Score("order-pipeline", separate, Consumer));
    }

    [Fact]
    public void OrderPipeline_ForEachStyleWithOneSharedRole_ScoresBelowOne()
    {
        var shared = ForEachStyle(OrderPipeline).Replace("aws_iam_role.lambda[\"consumer\"].arn", "aws_iam_role.shared.arn", StringComparison.Ordinal)
            .Replace("aws_iam_role.lambda[\"reader\"].arn", "aws_iam_role.shared.arn", StringComparison.Ordinal)
            .Replace("aws_iam_role.lambda[\"api\"].arn", "aws_iam_role.shared.arn", StringComparison.Ordinal)
            + "\nresource \"aws_iam_role\" \"shared\" { name = \"shared\" }\n";

        Assert.True(Score("order-pipeline", shared, Consumer) < 1m);
    }

    private static string ForEachStyle(string design)
    {
        var start = design.IndexOf("resource \"aws_iam_role\" \"api\"", StringComparison.Ordinal);
        var end = design.IndexOf("resource \"aws_sqs_queue\" \"dlq\"", StringComparison.Ordinal);
        design = design[..start] + """
            locals {
              functions = ["api", "consumer", "reader"]
            }

            resource "aws_iam_role" "lambda" {
              for_each = toset(local.functions)
              name     = "orders-${each.key}"
            }


            """ + design[end..];
        design = design
            .Replace("role = aws_iam_role.api.arn", "role = aws_iam_role.lambda[\"api\"].arn", StringComparison.Ordinal)
            .Replace("role = aws_iam_role.consumer.arn", "role = aws_iam_role.lambda[\"consumer\"].arn", StringComparison.Ordinal)
            .Replace("role = aws_iam_role.reader.arn", "role = aws_iam_role.lambda[\"reader\"].arn", StringComparison.Ordinal);
        var logs = design.IndexOf("resource \"aws_cloudwatch_log_group\" \"api\"", StringComparison.Ordinal);
        return design[..logs] + """
            resource "aws_cloudwatch_log_group" "lambda" {
              for_each          = toset(local.functions)
              name              = "/aws/lambda/orders-${each.key}"
              retention_in_days = 14
            }
            """;
    }

    /// <summary>Two Lambdas where three were asked for: the GET route folded into the POST handler.</summary>
    [Fact]
    public void OrderPipeline_TwoLambdas_ScoresBelowOne()
    {
        var twoLambdas = OrderPipeline.Replace("runtime = \"python3.12\" # reader", "runtime = \"python3.11\" # reader", StringComparison.Ordinal);

        Assert.True(Score("order-pipeline", twoLambdas, Consumer) < 1m);
    }

    [Theory]
    [InlineData(PhotoServerless)]
    [InlineData(PhotoWithRds)]
    public void PhotoApp_AnyReasonableReading_ScoresOne(string design)
    {
        Assert.Equal(1m, Score("photo-app", design));
    }

    /// <summary>Likes have to be stored somewhere; a bucket and an API alone cannot keep them.</summary>
    [Fact]
    public void PhotoApp_NoStoreForLikes_ScoresBelowOne()
    {
        var noStore = PhotoServerless.Replace("resource \"aws_dynamodb_table\" \"photos\"", "resource \"aws_sqs_queue\" \"photos\"", StringComparison.Ordinal);

        Assert.True(Score("photo-app", noStore) < 1m);
    }

    private static decimal Score(string task, string terraform, string? handler = null)
    {
        var expect = LoadSuite().Tasks.Single(item => item.Id == task).Expect ?? [];
        List<GeneratedFile> files = [new("main.tf", terraform)];
        if (handler is not null)
        {
            files.Add(new GeneratedFile("consumer.py", handler));
        }

        return FunctionalScore.SIntent(expect, IntentSource.From(files)) ?? 0m;
    }

    private static BenchmarkSuite LoadSuite()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "benchmarks", "pilot-suite.json");
            if (File.Exists(candidate))
            {
                return BenchmarkSuite.Load(File.ReadAllText(candidate));
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find benchmarks/pilot-suite.json.");
    }

    private const string TeamNotes = """
        provider "aws" { region = "eu-central-1" }

        resource "aws_apigatewayv2_api" "notes" {
          name          = "notes"
          protocol_type = "HTTP"
        }

        resource "aws_apigatewayv2_integration" "notes" {
          api_id           = aws_apigatewayv2_api.notes.id
          integration_type = "AWS_PROXY"
          integration_uri  = aws_lambda_function.notes.invoke_arn
        }

        resource "aws_apigatewayv2_route" "health" {
          api_id    = aws_apigatewayv2_api.notes.id
          route_key = "GET /health"
          target    = "integrations/${aws_apigatewayv2_integration.notes.id}"
        }

        resource "aws_apigatewayv2_route" "notes" {
          api_id    = aws_apigatewayv2_api.notes.id
          route_key = "POST /notes"
          target    = "integrations/${aws_apigatewayv2_integration.notes.id}"
        }

        resource "aws_lambda_function" "notes" {
          function_name = "notes"
          runtime       = "python3.12"
          role          = aws_iam_role.notes.arn
        }

        resource "aws_iam_role" "notes" { name = "notes" }

        resource "aws_iam_role_policy" "notes" {
          role = aws_iam_role.notes.id
          policy = jsonencode({
            Version = "2012-10-17"
            Statement = [{
              Effect   = "Allow"
              Action   = ["dynamodb:GetItem", "dynamodb:PutItem"]
              Resource = aws_dynamodb_table.notes.arn
            }]
          })
        }

        resource "aws_dynamodb_table" "notes" {
          name         = "notes"
          hash_key     = "noteId"
          billing_mode = "PAY_PER_REQUEST"
        }

        resource "aws_cloudwatch_log_group" "notes" {
          name              = "/aws/lambda/notes"
          retention_in_days = 7
        }
        """;

    private const string OrderPipeline = """
        provider "aws" { region = "eu-central-1" }

        resource "aws_api_gateway_rest_api" "orders" { name = "orders" }

        resource "aws_api_gateway_resource" "orders" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          parent_id   = aws_api_gateway_rest_api.orders.root_resource_id
          path_part   = "orders"
        }

        resource "aws_api_gateway_resource" "order" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          parent_id   = aws_api_gateway_resource.orders.id
          path_part   = "{id}"
        }

        resource "aws_api_gateway_method" "post" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          resource_id = aws_api_gateway_resource.orders.id
          http_method = "POST"
        }

        resource "aws_api_gateway_method" "get" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          resource_id = aws_api_gateway_resource.order.id
          http_method = "GET"
        }

        resource "aws_api_gateway_integration" "post" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          resource_id = aws_api_gateway_resource.orders.id
          http_method = aws_api_gateway_method.post.http_method
          type        = "AWS_PROXY"
          uri         = aws_lambda_function.api.invoke_arn
        }

        resource "aws_api_gateway_integration" "get" {
          rest_api_id = aws_api_gateway_rest_api.orders.id
          resource_id = aws_api_gateway_resource.order.id
          http_method = aws_api_gateway_method.get.http_method
          type        = "AWS_PROXY"
          uri         = aws_lambda_function.reader.invoke_arn
        }

        resource "aws_lambda_function" "api" {
          function_name = "orders-api"
          runtime = "python3.12" # api
          role = aws_iam_role.api.arn
          environment {
            variables = { QUEUE_URL = aws_sqs_queue.orders.url }
          }
        }

        resource "aws_lambda_function" "consumer" {
          function_name = "orders-consumer"
          runtime = "python3.12" # consumer
          role = aws_iam_role.consumer.arn
        }

        resource "aws_lambda_function" "reader" {
          function_name = "orders-reader"
          runtime = "python3.12" # reader
          role = aws_iam_role.reader.arn
        }

        resource "aws_iam_role" "api" { name = "orders-api" }
        resource "aws_iam_role" "consumer" { name = "orders-consumer" }
        resource "aws_iam_role" "reader" { name = "orders-reader" }

        resource "aws_sqs_queue" "dlq" {
          name = "orders-dlq"
        }

        resource "aws_sqs_queue" "orders" {
          name = "orders"
          redrive_policy = jsonencode({
            deadLetterTargetArn = aws_sqs_queue.dlq.arn
            maxReceiveCount     = 3
          })
        }

        resource "aws_lambda_event_source_mapping" "orders" {
          event_source_arn = aws_sqs_queue.orders.arn
          function_name    = aws_lambda_function.consumer.arn
        }

        resource "aws_dynamodb_table" "orders" {
          name         = "orders"
          hash_key     = "orderId"
          billing_mode = "PAY_PER_REQUEST"
        }

        resource "aws_s3_bucket" "receipts" {
          bucket = "order-receipts"
        }

        resource "aws_cloudwatch_log_group" "api" {
          name              = "/aws/lambda/orders-api"
          retention_in_days = 14
        }

        resource "aws_cloudwatch_log_group" "consumer" {
          name              = "/aws/lambda/orders-consumer"
          retention_in_days = 14
        }

        resource "aws_cloudwatch_log_group" "reader" {
          name              = "/aws/lambda/orders-reader"
          retention_in_days = 14
        }
        """;

    private const string Consumer = """
        import json
        import boto3

        s3 = boto3.client("s3")

        def handler(event, context):
            for record in event["Records"]:
                order = json.loads(record["body"])
                s3.put_object(Bucket="order-receipts", Key=order["orderId"] + ".json", Body=json.dumps(order))
        """;

    private const string PhotoServerless = """
        provider "aws" { region = "us-east-1" }

        resource "aws_s3_bucket" "photos" { bucket = "app-photos" }

        resource "aws_apigatewayv2_api" "app" {
          name          = "app"
          protocol_type = "HTTP"
        }

        resource "aws_apigatewayv2_integration" "app" {
          api_id          = aws_apigatewayv2_api.app.id
          integration_uri = aws_lambda_function.app.invoke_arn
        }

        resource "aws_lambda_function" "app" {
          function_name = "app"
          runtime       = "python3.12"
        }

        resource "aws_dynamodb_table" "photos" {
          name         = "photos"
          hash_key     = "photoId"
          billing_mode = "PAY_PER_REQUEST"
        }
        """;

    private const string PhotoWithRds = """
        provider "aws" { region = "eu-west-1" }

        resource "aws_s3_bucket" "uploads" { bucket = "uploads" }

        resource "aws_api_gateway_rest_api" "app" { name = "app" }

        resource "aws_api_gateway_integration" "app" {
          uri = aws_lambda_function.api.invoke_arn
        }

        resource "aws_lambda_function" "api" {
          function_name = "api"
          runtime       = "nodejs20.x"
        }

        resource "aws_db_instance" "likes" {
          engine         = "postgres"
          instance_class = "db.t4g.micro"
        }
        """;
}
