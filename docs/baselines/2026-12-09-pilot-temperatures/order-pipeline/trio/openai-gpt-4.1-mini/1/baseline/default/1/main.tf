terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

resource "aws_sqs_queue" "orders_dlq" {
  name                      = "orders-dlq"
  message_retention_seconds = 1209600 # 14 days
}

resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"

  hash_key = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  versioning {
    enabled = false
  }

  # enforce blocking all public access
  public_access_block {
    block_public_acls       = true
    block_public_policy     = true
    ignore_public_acls      = true
    restrict_public_buckets = true
  }
}

# Lambda Source files

resource "local_file" "post_orders_lambda_py" {
  content  = <<-EOT
import json
import boto3
import os

sqs = boto3.client('sqs')
queue_url = os.environ['QUEUE_URL']

def lambda_handler(event, context):
    order = json.loads(event['body'])
    # Send order JSON to the SQS queue
    sqs.send_message(QueueUrl=queue_url, MessageBody=json.dumps(order))
    return {
        "statusCode": 200,
        "body": json.dumps({"message": "Order received"})
    }
EOT
  filename = "post_orders_lambda.py"
}

resource "local_file" "process_orders_lambda_py" {
  content  = <<-EOT
import json
import boto3
import os
from botocore.exceptions import ClientError

dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')
sqs = boto3.client('sqs')

table_name = os.environ['TABLE_NAME']
bucket_name = os.environ['BUCKET_NAME']
dynamo_table = dynamodb.Table(table_name)


def lambda_handler(event, context):
    for record in event['Records']:
        try:
            order = json.loads(record['body'])
            order_id = order.get('orderId')
            if not order_id:
                raise ValueError('orderId missing in order')

            # Write to DynamoDB
            dynamo_table.put_item(Item=order)

            # Store JSON receipt in S3
            receipt_key = f"receipts/{order_id}.json"
            s3.put_object(Bucket=bucket_name, Key=receipt_key, Body=json.dumps(order), ContentType='application/json')

        except Exception as e:
            print(f"Error processing message: {e}")
            raise e
EOT
  filename = "process_orders_lambda.py"
}

resource "local_file" "get_orders_lambda_py" {
  content  = <<-EOT
import json
import boto3
import os

dynamodb = boto3.resource('dynamodb')
table_name = os.environ['TABLE_NAME']
dynamo_table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    order_id = event['pathParameters']['id']
    try:
        response = dynamo_table.get_item(Key={'orderId': order_id})
        item = response.get('Item')
        if not item:
            return {
                'statusCode': 404,
                'body': json.dumps({'message': 'Order not found'})
            }
        return {
            'statusCode': 200,
            'body': json.dumps(item)
        }
    except Exception as e:
        return {
            'statusCode': 500,
            'body': json.dumps({'message': str(e)})
        }
EOT
  filename = "get_orders_lambda.py"
}

# Archive files for Lambdas

data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.post_orders_lambda_py.filename
}

data "archive_file" "process_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.process_orders_lambda_py.filename
}

data "archive_file" "get_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.get_orders_lambda_py.filename
}

# IAM Roles and Policies

resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:SendMessage"],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:${var.region}:*:log-group:/aws/lambda/post-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "attach_post_orders_lambda_policy" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

resource "aws_iam_role" "process_orders_lambda_role" {
  name = "process-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "process_orders_lambda_policy" {
  name = "process-orders-lambda-policy"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["dynamodb:PutItem"],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["s3:PutObject"],
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow",
        Action = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = [
          "arn:aws:logs:${var.region}:*:log-group:/aws/lambda/process-orders-lambda:*"
        ]
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "attach_process_orders_lambda_policy" {
  role       = aws_iam_role.process_orders_lambda_role.name
  policy_arn = aws_iam_policy.process_orders_lambda_policy.arn
}

resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["dynamodb:GetItem"],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:${var.region}:*:log-group:/aws/lambda/get-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "attach_get_orders_lambda_policy" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

# Lambdas

resource "aws_lambda_function" "post_orders_lambda" {
  function_name = "post-orders-lambda"
  runtime       = "python3.12"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "post_orders_lambda.lambda_handler"

  filename         = data.archive_file.post_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.post_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  # Set log retention
  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }
}

resource "aws_cloudwatch_log_group" "post_orders_lambda_log_group" {
  name              = "/aws/lambda/post-orders-lambda"
  retention_in_days = 14
}

resource "aws_lambda_function" "process_orders_lambda" {
  function_name = "process-orders-lambda"
  runtime       = "python3.12"
  role          = aws_iam_role.process_orders_lambda_role.arn
  handler       = "process_orders_lambda.lambda_handler"

  filename         = data.archive_file.process_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.process_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.order_receipts.bucket
    }
  }

  # Set log retention
  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }

  # Trigger from SQS
  event_source_mapping {
    event_source_arn                   = aws_sqs_queue.orders.arn
    batch_size                         = 10
    starting_position                  = "LATEST"
    maximum_batching_window_in_seconds = 0
  }
}

resource "aws_cloudwatch_log_group" "process_orders_lambda_log_group" {
  name              = "/aws/lambda/process-orders-lambda"
  retention_in_days = 14
}

resource "aws_lambda_function" "get_orders_lambda" {
  function_name = "get-orders-lambda"
  runtime       = "python3.12"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "get_orders_lambda.lambda_handler"

  filename         = data.archive_file.get_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.get_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  # Set log retention
  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }
}

resource "aws_cloudwatch_log_group" "get_orders_lambda_log_group" {
  name              = "/aws/lambda/get-orders-lambda"
  retention_in_days = 14
}

# API Gateway REST API

resource "aws_api_gateway_rest_api" "orders_api" {
  name        = "orders-api"
  description = "REST API for orders backend"
}

# Resources

resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "order_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

# POST /orders

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_resource.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders_lambda.invoke_arn
}

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayPostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# GET /orders/{id}

resource "aws_api_gateway_method" "get_order" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.order_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.order_id_resource.id
  http_method = aws_api_gateway_method.get_order.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders_lambda.invoke_arn
}

resource "aws_lambda_permission" "apigw_get_order" {
  statement_id  = "AllowAPIGatewayGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and Stage

resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on  = [aws_api_gateway_integration.post_orders_lambda, aws_api_gateway_integration.get_orders_lambda]
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}
