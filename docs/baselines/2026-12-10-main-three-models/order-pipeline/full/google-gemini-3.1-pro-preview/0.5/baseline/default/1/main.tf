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
      Project = "OrderBackend"
    }
  }
}

# S3 Bucket
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_public_access_block" "order_receipts" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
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

  point_in_time_recovery {
    enabled = true
  }
}

# SQS Queues
resource "aws_sqs_queue" "orders_dlq" {
  name                    = "orders-dlq"
  sqs_managed_sse_enabled = true
}

resource "aws_sqs_queue" "orders" {
  name                    = "orders"
  sqs_managed_sse_enabled = true
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# IAM Roles and Policies
data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "post_orders" {
  name               = "post_orders_role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy" "post_orders" {
  name = "post_orders_policy"
  role = aws_iam_role.post_orders.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = "sqs:SendMessage"
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "${aws_cloudwatch_log_group.post_orders.arn}:*"
      }
    ]
  })
}

resource "aws_iam_role" "process_orders" {
  name               = "process_orders_role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy" "process_orders" {
  name = "process_orders_policy"
  role = aws_iam_role.process_orders.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = "dynamodb:PutItem"
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = "s3:PutObject"
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "${aws_cloudwatch_log_group.process_orders.arn}:*"
      }
    ]
  })
}

resource "aws_iam_role" "get_orders" {
  name               = "get_orders_role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy" "get_orders" {
  name = "get_orders_policy"
  role = aws_iam_role.get_orders.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = "dynamodb:GetItem"
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "${aws_cloudwatch_log_group.get_orders.arn}:*"
      }
    ]
  })
}

# Lambda Handlers
data "archive_file" "post_orders" {
  type        = "zip"
  output_path = "post_orders.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

data "archive_file" "process_orders" {
  type        = "zip"
  output_path = "process_orders.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

data "archive_file" "get_orders" {
  type        = "zip"
  output_path = "get_orders.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

# CloudWatch Log Groups
resource "aws_cloudwatch_log_group" "post_orders" {
  name              = "/aws/lambda/post_orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "process_orders" {
  name              = "/aws/lambda/process_orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders" {
  name              = "/aws/lambda/get_orders"
  retention_in_days = 14
}

# Lambda Functions
resource "aws_lambda_function" "post_orders" {
  function_name    = "post_orders"
  role             = aws_iam_role.post_orders.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.post_orders.output_path
  source_code_hash = data.archive_file.post_orders.output_base64sha256
  depends_on       = [aws_cloudwatch_log_group.post_orders]
}

resource "aws_lambda_function" "process_orders" {
  function_name    = "process_orders"
  role             = aws_iam_role.process_orders.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.process_orders.output_path
  source_code_hash = data.archive_file.process_orders.output_base64sha256
  depends_on       = [aws_cloudwatch_log_group.process_orders]
}

resource "aws_lambda_function" "get_orders" {
  function_name    = "get_orders"
  role             = aws_iam_role.get_orders.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.get_orders.output_path
  source_code_hash = data.archive_file.get_orders.output_base64sha256
  depends_on       = [aws_cloudwatch_log_group.get_orders]
}

# SQS Event Source Mapping
resource "aws_lambda_event_source_mapping" "sqs_orders" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.process_orders.arn
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "api" {
  name = "orders-api"
}

resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

resource "aws_api_gateway_resource" "order_id" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "get_orders" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.order_id.id
  http_method             = aws_api_gateway_method.get_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

resource "aws_api_gateway_deployment" "api" {
  rest_api_id = aws_api_gateway_rest_api.api.id

  depends_on = [
    aws_api_gateway_integration.post_orders,
    aws_api_gateway_integration.get_orders
  ]

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "api" {
  deployment_id = aws_api_gateway_deployment.api.id
  rest_api_id   = aws_api_gateway_rest_api.api.id
  stage_name    = "prod"
}

# Lambda Permissions for API Gateway
resource "aws_lambda_permission" "post_orders_apigw" {
  statement_id  = "AllowExecutionFromAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "get_orders_apigw" {
  statement_id  = "AllowExecutionFromAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}
