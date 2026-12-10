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

# SQS DLQ
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"

  redrive_policy = null
}

# SQS main queue with DLQ
resource "aws_sqs_queue" "orders" {
  name = "orders"

  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# DynamoDB table
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# S3 bucket for receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  versioning {
    enabled = false
  }

  server_side_encryption_configuration {
    rule {
      apply_server_side_encryption_by_default {
        sse_algorithm = "AES256"
      }
    }
  }
}

resource "aws_s3_bucket_public_access_block" "order_receipts" {
  bucket = aws_s3_bucket.order_receipts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM roles and policies

# POST /orders Lambda role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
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
        Effect = "Allow",
        Action = [
          "sqs:SendMessage"
        ],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

# Process queue Lambda role
resource "aws_iam_role" "process_orders_lambda_role" {
  name = "process-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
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
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem"
        ],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject"
        ],
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow",
        Action = [
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "process_orders_lambda_attach" {
  role       = aws_iam_role.process_orders_lambda_role.name
  policy_arn = aws_iam_policy.process_orders_lambda_policy.arn
}

# GET /orders/{id} Lambda role
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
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
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem"
        ],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

# Lambda functions

locals {
  lambda_runtime = "python3.12"
}

# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = local.lambda_runtime

  filename         = data.archive_file.post_orders_lambda.output_path
  source_code_hash = data.archive_file.post_orders_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  tags = {
    Name = "post-orders"
  }

  # Logs retention
  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }
}

data "archive_file" "post_orders_lambda" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_lambda.zip"
}

resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

# Process queue Lambda
resource "aws_lambda_function" "process_orders" {
  function_name = "process-orders"
  role          = aws_iam_role.process_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = local.lambda_runtime

  filename         = data.archive_file.process_orders_lambda.output_path
  source_code_hash = data.archive_file.process_orders_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET   = aws_s3_bucket.order_receipts.bucket
    }
  }

  tags = {
    Name = "process-orders"
  }

  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }
}

data "archive_file" "process_orders_lambda" {
  type        = "zip"
  source_file = "process_orders_handler.py"
  output_path = "process_orders_lambda.zip"
}

resource "aws_cloudwatch_log_group" "process_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.process_orders.function_name}"
  retention_in_days = 14
}

# Event source mapping for SQS to process_orders Lambda
resource "aws_lambda_event_source_mapping" "orders_queue_mapping" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.process_orders.arn
  batch_size                         = 10
  maximum_batching_window_in_seconds = 0
  enabled                            = true
  maximum_retry_attempts             = 2
}

# GET /orders/{id} Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = local.lambda_runtime

  filename         = data.archive_file.get_orders_lambda.output_path
  source_code_hash = data.archive_file.get_orders_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  tags = {
    Name = "get-orders"
  }

  lifecycle {
    ignore_changes = [filename, source_code_hash]
  }
}

data "archive_file" "get_orders_lambda" {
  type        = "zip"
  source_file = "get_orders_handler.py"
  output_path = "get_orders_lambda.zip"
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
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

# Integration POST /orders
resource "aws_api_gateway_integration" "post_orders" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Method GET /orders/{id}
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration GET /orders/{id}
resource "aws_api_gateway_integration" "get_orders_id" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id.id
  http_method = aws_api_gateway_method.get_orders_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders,
    aws_api_gateway_integration.get_orders_id
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}
