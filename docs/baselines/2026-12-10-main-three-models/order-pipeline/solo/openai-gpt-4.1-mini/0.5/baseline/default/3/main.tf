terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.0.0"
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

# SQS Queues
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# DynamoDB Table
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# S3 Bucket for receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  # Block all public access
  public_access_block {
    block_public_acls       = true
    block_public_policy     = true
    ignore_public_acls      = true
    restrict_public_buckets = true
  }
}

# IAM Roles and Policies

# POST /orders Lambda IAM Role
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
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.post_orders_zip.output_path
  source_code_hash = data.archive_file.post_orders_zip.output_base64sha256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  depends_on = [aws_iam_role_policy.post_orders_lambda_policy]
  tags = {
    Name = "post-orders"
  }
}

data "archive_file" "post_orders_zip" {
  type        = "zip"
  source_file = "post_orders/handler.py"
  output_path = "post_orders/handler.zip"
}

# SQS Consumer Lambda IAM Role
resource "aws_iam_role" "consume_orders_lambda_role" {
  name = "consume-orders-lambda-role"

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

resource "aws_iam_role_policy" "consume_orders_lambda_policy" {
  name = "consume-orders-lambda-policy"
  role = aws_iam_role.consume_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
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
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# SQS Consumer Lambda
resource "aws_lambda_function" "consume_orders" {
  function_name = "consume-orders"
  role          = aws_iam_role.consume_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.consume_orders_zip.output_path
  source_code_hash = data.archive_file.consume_orders_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.order_receipts.bucket
    }
  }

  depends_on = [aws_iam_role_policy.consume_orders_lambda_policy]
  tags = {
    Name = "consume-orders"
  }
}

data "archive_file" "consume_orders_zip" {
  type        = "zip"
  source_file = "consume_orders/handler.py"
  output_path = "consume_orders/handler.zip"
}

# Event source mapping for SQS consumer
resource "aws_lambda_event_source_mapping" "consume_orders_mapping" {
  event_source_arn       = aws_sqs_queue.orders.arn
  function_name          = aws_lambda_function.consume_orders.arn
  batch_size             = 10
  enabled                = true
  maximum_retry_attempts = 2
}

# GET /orders/{id} Lambda IAM Role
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
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# GET /orders Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.get_orders_zip.output_path
  source_code_hash = data.archive_file.get_orders_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_iam_role_policy.get_orders_lambda_policy]
  tags = {
    Name = "get-orders"
  }
}

data "archive_file" "get_orders_zip" {
  type        = "zip"
  source_file = "get_orders/handler.py"
  output_path = "get_orders/handler.zip"
}

# CloudWatch Log Groups for Lambdas with 14 days retention
resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/post-orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consume_orders_logs" {
  name              = "/aws/lambda/consume-orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/get-orders"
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
resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "post_orders_api_gw" {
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
  request_parameters = {
    "method.request.path.id" = true
  }
}

# Integration GET /orders/{id}
resource "aws_api_gateway_integration" "get_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id.id
  http_method = aws_api_gateway_method.get_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "get_orders_api_gw" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and Stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_orders_lambda
  ]
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "orders_api_stage" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
  stage_name    = "prod"
}
