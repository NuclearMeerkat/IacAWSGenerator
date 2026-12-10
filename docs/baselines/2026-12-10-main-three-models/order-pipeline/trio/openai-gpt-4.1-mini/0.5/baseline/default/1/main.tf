terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.0"
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

# Dead-letter queue for orders
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

# Main orders queue with DLQ configured
resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# DynamoDB table for orders
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# S3 bucket for order receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  # Block all public access
  public_access_block_configuration {
    block_public_acls       = true
    block_public_policy     = true
    ignore_public_acls      = true
    restrict_public_buckets = true
  }
}

# IAM Role and Policy for POST /orders Lambda (sends to SQS)
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  role = aws_iam_role.post_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["sqs:SendMessage"]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

# IAM Role and Policy for Consumer Lambda (reads SQS, writes DynamoDB, writes S3)
resource "aws_iam_role" "consumer_lambda_role" {
  name = "consumer-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "consumer_lambda_policy" {
  name = "consumer-lambda-policy"
  role = aws_iam_role.consumer_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

# IAM Role and Policy for GET /orders/{id} Lambda (reads DynamoDB)
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"
  role = aws_iam_role.get_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["dynamodb:GetItem"]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

# Lambda function for POST /orders
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = "python3.12"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.post_orders_zip.output_path
  source_code_hash = data.archive_file.post_orders_zip.output_base64sha256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.id
    }
  }
}

data "archive_file" "post_orders_zip" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_handler.zip"
}

# Lambda function for consumer
resource "aws_lambda_function" "consumer" {
  function_name = "orders-consumer"
  runtime       = "python3.12"
  role          = aws_iam_role.consumer_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.consumer_zip.output_path
  source_code_hash = data.archive_file.consumer_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.order_receipts.bucket
    }
  }
}

data "archive_file" "consumer_zip" {
  type        = "zip"
  source_file = "consumer_handler.py"
  output_path = "consumer_handler.zip"
}

# Lambda function for GET /orders/{id}
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  runtime       = "python3.12"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.get_orders_zip.output_path
  source_code_hash = data.archive_file.get_orders_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }
}

data "archive_file" "get_orders_zip" {
  type        = "zip"
  source_file = "get_orders_handler.py"
  output_path = "get_orders_handler.zip"
}

# Event Source Mapping for SQS -> Consumer Lambda
resource "aws_lambda_event_source_mapping" "orders_sqs_to_consumer" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.consumer.arn
  batch_size                         = 10
  enabled                            = true
  maximum_batching_window_in_seconds = 0
}

# API Gateway REST API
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

# Method POST /orders
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

# Integration POST /orders -> Lambda
resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "post_orders_apigw" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Method GET /orders/{id}
resource "aws_api_gateway_method" "get_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration GET /orders/{id} -> Lambda
resource "aws_api_gateway_integration" "get_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id.id
  http_method = aws_api_gateway_method.get_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "get_orders_apigw" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# CloudWatch Log Groups for Lambdas with 14 day retention
resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consumer_logs" {
  name              = "/aws/lambda/${aws_lambda_function.consumer.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}
