terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.4.0"
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

# SQS dead-letter queue
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

# SQS main queue with dead-letter queue
resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# DynamoDB table orders
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# Private S3 bucket for order receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_acl" "order_receipts_acl" {
  bucket = aws_s3_bucket.order_receipts.id
  acl    = "private"
}

resource "aws_s3_bucket_public_access_block" "order_receipts" {
  bucket = aws_s3_bucket.order_receipts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM role for POST /orders Lambda
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  role = aws_iam_role.post_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:SendMessage"],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/post-orders-lambda:*"
      }
    ]
  })
}

# IAM role for SQS consumer Lambda
resource "aws_iam_role" "consume_orders_lambda_role" {
  name = "consume-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "consume_orders_lambda_policy" {
  name = "consume-orders-lambda-policy"
  role = aws_iam_role.consume_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"],
        Resource = aws_sqs_queue.orders.arn
      },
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
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/consume-orders-lambda:*"
      }
    ]
  })
}

# IAM role for GET /orders/{id} Lambda
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"
  role = aws_iam_role.get_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["dynamodb:GetItem"],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/get-orders-lambda:*"
      }
    ]
  })
}

# POST /orders Lambda source and archive
resource "local_file" "post_orders_lambda_py" {
  filename = "post_orders_lambda.py"
  content  = <<-EOT
import json
import boto3
import os

sqs = boto3.client('sqs')
queue_url = os.environ['SQS_QUEUE_URL']

def lambda_handler(event, context):
    body = json.loads(event['body'])
    message = json.dumps(body)
    sqs.send_message(QueueUrl=queue_url, MessageBody=message)
    return {
        'statusCode': 202,
        'body': json.dumps({'message': 'Order received'})
    }
EOT
}

data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.post_orders_lambda_py.filename
  output_path = "post_orders_lambda.zip"
}

resource "aws_lambda_function" "post_orders_lambda" {
  function_name = "post-orders-lambda"
  runtime       = "python3.12"
  handler       = "post_orders_lambda.lambda_handler"
  role          = aws_iam_role.post_orders_lambda_role.arn

  filename         = data.archive_file.post_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.post_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      SQS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }
}

# SQS event source mapping for consume-orders-lambda
resource "aws_lambda_event_source_mapping" "orders_sqs_event" {
  event_source_arn       = aws_sqs_queue.orders.arn
  function_name          = aws_lambda_function.consume_orders_lambda.arn
  batch_size             = 10
  enabled                = true
  maximum_retry_attempts = 3
}

# consume-orders Lambda source and archive
resource "local_file" "consume_orders_lambda_py" {
  filename = "consume_orders_lambda.py"
  content  = <<-EOT
import json
import boto3
import os

dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')
table = dynamodb.Table(os.environ['DDB_TABLE_NAME'])
bucket = os.environ['S3_BUCKET_NAME']

def lambda_handler(event, context):
    for record in event['Records']:
        body = json.loads(record['body'])
        order_id = body['orderId']
        table.put_item(Item=body)
        receipt_key = f"{order_id}.json"
        s3.put_object(Bucket=bucket, Key=receipt_key, Body=json.dumps(body), ContentType='application/json')
EOT
}

data "archive_file" "consume_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.consume_orders_lambda_py.filename
  output_path = "consume_orders_lambda.zip"
}

resource "aws_lambda_function" "consume_orders_lambda" {
  function_name = "consume-orders-lambda"
  runtime       = "python3.12"
  handler       = "consume_orders_lambda.lambda_handler"
  role          = aws_iam_role.consume_orders_lambda_role.arn

  filename         = data.archive_file.consume_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.consume_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE_NAME = aws_dynamodb_table.orders.name
      S3_BUCKET_NAME = aws_s3_bucket.order_receipts.bucket
    }
  }
}

# GET /orders/{id} Lambda source and archive
resource "local_file" "get_orders_lambda_py" {
  filename = "get_orders_lambda.py"
  content  = <<-EOT
import json
import boto3
import os
from urllib.parse import unquote_plus

dynamodb = boto3.resource('dynamodb')
table = dynamodb.Table(os.environ['DDB_TABLE_NAME'])

def lambda_handler(event, context):
    order_id = event['pathParameters']['id']
    response = table.get_item(Key={'orderId': order_id})
    if 'Item' in response:
        return {
            'statusCode': 200,
            'body': json.dumps(response['Item'])
        }
    else:
        return {
            'statusCode': 404,
            'body': json.dumps({'message': 'Order not found'})
        }
EOT
}

data "archive_file" "get_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.get_orders_lambda_py.filename
  output_path = "get_orders_lambda.zip"
}

resource "aws_lambda_function" "get_orders_lambda" {
  function_name = "get-orders-lambda"
  runtime       = "python3.12"
  handler       = "get_orders_lambda.lambda_handler"
  role          = aws_iam_role.get_orders_lambda_role.arn

  filename         = data.archive_file.get_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.get_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }
}

# CloudWatch log groups for Lambdas with 14-day retention
resource "aws_cloudwatch_log_group" "post_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders_lambda.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consume_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.consume_orders_lambda.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders_lambda.function_name}"
  retention_in_days = 14
}

# REST API Gateway
resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

# Resource /orders
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

# Resource /orders/{id}
resource "aws_api_gateway_resource" "orders_id" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

# POST /orders method
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

# Integration POST /orders -> post_orders_lambda
resource "aws_api_gateway_integration" "post_orders_lambda_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders_lambda.invoke_arn
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration GET /orders/{id} -> get_orders_lambda
resource "aws_api_gateway_integration" "get_orders_lambda_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_id.id
  http_method             = aws_api_gateway_method.get_orders_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders_lambda.invoke_arn
}

# Lambda permissions for API Gateway invocation
resource "aws_lambda_permission" "post_orders_api_gateway" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "get_orders_api_gateway" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and prod stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda_integration,
    aws_api_gateway_integration.get_orders_lambda_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
  stage_name    = "prod"
}
