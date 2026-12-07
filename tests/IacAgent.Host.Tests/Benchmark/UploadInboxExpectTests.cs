using IacAgent.Core;
using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class UploadInboxExpectTests
{
    [Fact]
    public void SIntent_CompleteInbox_ScoresOne()
    {
        var expect = Load();
        var source = IntentSource.From([new GeneratedFile("main.tf", Inbox), new GeneratedFile("api.py", Handler)]);

        Assert.Equal(21m, expect.Sum(check => check.Weight));
        Assert.Equal(1m, FunctionalScore.SIntent(expect, source));
    }

    [Fact]
    public void SIntent_HelloApi_ScoresOnlyTheApi()
    {
        var expect = Load();
        var source = IntentSource.From([new GeneratedFile("main.tf", """
            resource "aws_lambda_function" "hello" { runtime = "nodejs20.x" }
            resource "aws_apigatewayv2_api" "hello" {}
            """)]);

        Assert.Equal(2m / 21m, FunctionalScore.SIntent(expect, source));
    }

    [Fact]
    public void SIntent_ChildRoute_DoesNotCountAsTheCollection()
    {
        var expect = Load();
        var source = IntentSource.From([new GeneratedFile("main.tf", Inbox.Replace(
            """
            resource "aws_api_gateway_method" "get_uploads" {
              resource_id = aws_api_gateway_resource.uploads.id
              http_method = "GET"
            }
            """,
            string.Empty,
            StringComparison.Ordinal))]);

        Assert.False(expect.Single(check => check.Routes is not null).IsMet(source));
    }

    [Fact]
    public void SIntent_SameLambdaForBothRoles_FailsTheConsumerCheck()
    {
        var expect = Load();
        var source = IntentSource.From([
            new GeneratedFile("main.tf", Inbox.Replace("aws_lambda_function.worker.arn", "aws_lambda_function.api.arn", StringComparison.Ordinal)),
            new GeneratedFile("api.py", Handler),
        ]);

        var consumer = expect.Single(check => check.Label.Contains("function_name", StringComparison.Ordinal));
        Assert.False(consumer.IsMet(source));
    }

    [Fact]
    public void SIntent_RootFromADataSource_StillFindsTheRoutes()
    {
        var expect = Load();
        var terraform = Inbox.Replace(
            "parent_id = aws_api_gateway_rest_api.uploads.root_resource_id",
            "parent_id = data.aws_api_gateway_resource.root.id",
            StringComparison.Ordinal)
            + """

            data "aws_api_gateway_resource" "root" {
              rest_api_id = aws_api_gateway_rest_api.uploads.id
              path        = "/"
            }
            """;
        var source = IntentSource.From([new GeneratedFile("main.tf", terraform), new GeneratedFile("api.py", Handler)]);

        Assert.True(expect.Single(check => check.Routes is not null).IsMet(source));
        Assert.Equal(1m, FunctionalScore.SIntent(expect, source));
    }

    [Fact]
    public void SIntent_InterpolatedBucket_FailsTheNameCheck()
    {
        var expect = Load();
        var terraform = Inbox.Replace("local.bucket_name", "\"upload-manifests-${data.aws_caller_identity.current.account_id}\"", StringComparison.Ordinal);
        var source = IntentSource.From([new GeneratedFile("main.tf", terraform), new GeneratedFile("api.py", Handler)]);

        Assert.False(expect.Single(check => check.Label.Contains("bucket=", StringComparison.Ordinal)).IsMet(source));
    }

    private static IReadOnlyList<IntentCheck> Load()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "benchmarks", "upload-inbox.json");
            if (File.Exists(candidate))
            {
                return BenchmarkSuite.Load(File.ReadAllText(candidate)).Tasks[0].Expect ?? [];
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find benchmarks/upload-inbox.json.");
    }

    private const string Inbox = """
        provider "aws" {
          region = var.region
        }

        variable "region" {
          default = "eu-west-1"
        }

        locals {
          queue_name  = "uploads"
          table_name  = "uploads"
          bucket_name = "upload-manifests"
        }

        resource "aws_api_gateway_rest_api" "uploads" {
          name = "uploads"
        }

        resource "aws_api_gateway_resource" "uploads" {
          parent_id = aws_api_gateway_rest_api.uploads.root_resource_id
          path_part = "uploads"
        }

        resource "aws_api_gateway_resource" "item" {
          parent_id = aws_api_gateway_resource.uploads.id
          path_part = "{id}"
        }

        resource "aws_api_gateway_method" "post_uploads" {
          resource_id = aws_api_gateway_resource.uploads.id
          http_method = "POST"
        }

        resource "aws_api_gateway_method" "get_uploads" {
          resource_id = aws_api_gateway_resource.uploads.id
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

        resource "aws_sqs_queue" "uploads" {
          name = local.queue_name
        }

        resource "aws_lambda_event_source_mapping" "uploads" {
          event_source_arn = aws_sqs_queue.uploads.arn
          function_name    = aws_lambda_function.worker.arn
        }

        resource "aws_dynamodb_table" "uploads" {
          name     = local.table_name
          hash_key = "id"
        }

        resource "aws_s3_bucket" "manifests" {
          bucket = local.bucket_name
        }
        """;

    private const string Handler = """
        def post(event):
            fileName = event["fileName"]
            contentType = event["contentType"]
            page = event.get("page", 1)
            limit = event.get("limit", 20)
            status = "STORED"
            sqs.send_message(QueueUrl="uploads", MessageBody=fileName)
            s3.put_object(Bucket="upload-manifests", Key=fileName, ContentType=contentType)
        """;
}
