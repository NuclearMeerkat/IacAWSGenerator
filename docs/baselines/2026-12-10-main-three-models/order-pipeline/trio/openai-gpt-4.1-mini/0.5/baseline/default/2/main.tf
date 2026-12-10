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

  # no public access
  redrive_policy = null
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

  # Block all public access
  public_access_block {
    block_public_acls       = true
    block_public_policy     = true
    ignore_public_acls      = true
    restrict_public_buckets = true
  }
}

##########################
# IAM Roles and Policies
##########################

# POST /orders Lambda IAM Role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action = "sts:AssumeRole",
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      }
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
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

# SQS Consumer Lambda IAM Role
resource "aws_iam_role" "consume_orders_lambda_role" {
  name = "consume-orders-lambda-role"

  assume_role_policy = aws_iam_role.post_orders_lambda_role.assume_role_policy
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
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

# GET /orders/{id} Lambda IAM Role
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = aws_iam_role.post_orders_lambda_role.assume_role_policy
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
        Resource = "arn:aws:logs:${var.region}:*:*"
      }
    ]
  })
}

##########################
# Lambda Functions
##########################

locals {
  lambda_runtime = "python3.12"
}

# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = local.lambda_runtime
  handler       = "post_orders.handler"
  role          = aws_iam_role.post_orders_lambda_role.arn

  filename         = data.archive_file.post_orders_lambda.output_path
  source_code_hash = data.archive_file.post_orders_lambda.output_base64sha256

  environment {
    variables = {
      SQS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  # Logs retention
  lifecycle {
    ignore_changes = [source_code_hash]
  }
}

data "archive_file" "post_orders_lambda" {
  type        = "zip"
  source_file = "post_orders.py"
  output_path = "post_orders.zip"
}

# SQS Consumer Lambda
resource "aws_lambda_function" "consume_orders" {
  function_name = "consume-orders"
  runtime       = local.lambda_runtime
  handler       = "consume_orders.handler"
  role          = aws_iam_role.consume_orders_lambda_role.arn

  filename         = data.archive_file.consume_orders_lambda.output_path
  source_code_hash = data.archive_file.consume_orders_lambda.output_base64sha256

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
      S3_BUCKET      = aws_s3_bucket.order_receipts.bucket
    }
  }

  lifecycle {
    ignore_changes = [source_code_hash]
  }
}

data "archive_file" "consume_orders_lambda" {
  type        = "zip"
  source_file = "consume_orders.py"
  output_path = "consume_orders.zip"
}

# GET /orders/{id} Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  runtime       = local.lambda_runtime
  handler       = "get_orders.handler"
  role          = aws_iam_role.get_orders_lambda_role.arn

  filename         = data.archive_file.get_orders_lambda.output_path
  source_code_hash = data.archive_file.get_orders_lambda.output_base64sha256

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
    }
  }

  lifecycle {
    ignore_changes = [source_code_hash]
  }
}

data "archive_file" "get_orders_lambda" {
  type        = "zip"
  source_file = "get_orders.py"
  output_path = "get_orders.zip"
}

##########################
# CloudWatch Log Groups for Lambdas with 14 day retention
##########################

resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consume_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.consume_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}

##########################
# Lambda Event Source Mapping for SQS consumer
##########################

resource "aws_lambda_event_source_mapping" "consume_orders_sqs" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consume_orders.arn
  batch_size       = 10
  enabled          = true
}

##########################
# API Gateway REST API
##########################

resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

# Root resource id
data "aws_api_gateway_resource" "root" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  path        = "/"
}

# /orders resource
resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = data.aws_api_gateway_resource.root.id
  path_part   = "orders"
}

# /orders/{id} resource
resource "aws_api_gateway_resource" "orders_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

# POST /orders Method
resource "aws_api_gateway_method" "post_orders_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_resource.id
  http_method = aws_api_gateway_method.post_orders_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

# GET /orders/{id} Method
resource "aws_api_gateway_method" "get_orders_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id_resource.id
  http_method = aws_api_gateway_method.get_orders_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

# Permissions for API Gateway to invoke Lambdas
resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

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
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_orders_integration
  ]
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}

variable "region" {
  type    = string
  default = "eu-central-1"
}
