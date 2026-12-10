# Escalation

Outcome: GateFailed

## Remaining issues
- validate main.tf:234 [error] Invalid combination of arguments: Invalid combination of arguments. "filename": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:234 [error] Invalid combination of arguments: Invalid combination of arguments. "s3_bucket": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:234 [error] Invalid combination of arguments: Invalid combination of arguments. "image_uri": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:210 [error] Invalid combination of arguments: Invalid combination of arguments. "s3_bucket": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:210 [error] Invalid combination of arguments: Invalid combination of arguments. "filename": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:210 [error] Invalid combination of arguments: Invalid combination of arguments. "image_uri": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:195 [error] Invalid combination of arguments: Invalid combination of arguments. "s3_bucket": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:195 [error] Invalid combination of arguments: Invalid combination of arguments. "image_uri": one of `filename,image_uri,s3_bucket` must be specified
- validate main.tf:195 [error] Invalid combination of arguments: Invalid combination of arguments. "filename": one of `filename,image_uri,s3_bucket` must be specified
Advisory findings: 40.

## Last attempt

### main.tf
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

# SQS Dead Letter Queue
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

# SQS Queue with DLQ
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

  hash_key = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# S3 Bucket for receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM Role and Policy for POST /orders Lambda (send message to SQS)
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post_orders_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action = "sts:AssumeRole"
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
    }]
  })
}

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name = "post_orders_lambda_policy"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["sqs:SendMessage"]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

# IAM Role and Policy for SQS consumer Lambda (write to DynamoDB and S3)
resource "aws_iam_role" "process_orders_lambda_role" {
  name = "process_orders_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action = "sts:AssumeRole"
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
    }]
  })
}

resource "aws_iam_policy" "process_orders_lambda_policy" {
  name = "process_orders_lambda_policy"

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
        Effect   = "Allow"
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "process_orders_lambda_attach" {
  role       = aws_iam_role.process_orders_lambda_role.name
  policy_arn = aws_iam_policy.process_orders_lambda_policy.arn
}

# IAM Role and Policy for GET /orders/{id} Lambda (read from DynamoDB)
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get_orders_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action = "sts:AssumeRole"
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
    }]
  })
}

resource "aws_iam_policy" "get_orders_lambda_policy" {
  name = "get_orders_lambda_policy"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["dynamodb:GetItem"]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

# Lambda function: POST /orders (send order to SQS) without filename and source_code_hash
resource "aws_lambda_function" "post_orders" {
  function_name = "post_orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"

  role = aws_iam_role.post_orders_lambda_role.arn

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }
}

# Lambda function: SQS consumer (process orders) without filename and source_code_hash
resource "aws_lambda_function" "process_orders" {
  function_name = "process_orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"

  role = aws_iam_role.process_orders_lambda_role.arn

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET   = aws_s3_bucket.order_receipts.bucket
    }
  }
}

# Lambda event source mapping for SQS consumer
resource "aws_lambda_event_source_mapping" "orders_queue_mapping" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.process_orders.arn
  batch_size       = 10
  enabled          = true
}

# Lambda function: GET /orders/{id} (read order from DynamoDB) without filename and source_code_hash
resource "aws_lambda_function" "get_orders" {
  function_name = "get_orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"

  role = aws_iam_role.get_orders_lambda_role.arn

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "orders_api" {
  name        = "orders-api"
  description = "REST API for order backend"
}

# Resource /orders
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

# Resource /orders/{id}
resource "aws_api_gateway_resource" "order_id" {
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

# Integration POST /orders -> Lambda
resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_order" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"

  request_parameters = {
    "method.request.path.id" = true
  }
}

# Integration GET /orders/{id} -> Lambda
resource "aws_api_gateway_integration" "get_order_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.order_id.id
  http_method = aws_api_gateway_method.get_order.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

# Deployment
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_order_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "allow_api_post_orders" {
  statement_id  = "AllowExecutionFromAPIPostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "allow_api_get_orders" {
  statement_id  = "AllowExecutionFromAPIGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# CloudWatch Log Groups for Lambdas with 14-day retention
resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "process_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.process_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}

variable "region" {
  default = "eu-central-1"
}

