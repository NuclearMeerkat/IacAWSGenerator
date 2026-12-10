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

# API Gateway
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

resource "aws_api_gateway_method" "get_order" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_order" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.order_id.id
  http_method             = aws_api_gateway_method.get_order.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_order.invoke_arn
}

resource "aws_api_gateway_deployment" "api" {
  rest_api_id = aws_api_gateway_rest_api.api.id

  depends_on = [
    aws_api_gateway_integration.post_orders,
    aws_api_gateway_integration.get_order
  ]
}

resource "aws_api_gateway_stage" "prod" {
  deployment_id = aws_api_gateway_deployment.api.id
  rest_api_id   = aws_api_gateway_rest_api.api.id
  stage_name    = "prod"
}

# Lambda 1: POST /orders
data "archive_file" "post_orders" {
  type        = "zip"
  output_path = "post_orders.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

resource "aws_iam_role" "post_orders" {
  name = "post-orders-role"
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

resource "aws_iam_role_policy" "post_orders" {
  name = "post-orders-policy"
  role = aws_iam_role.post_orders.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Effect   = "Allow"
        Resource = "${aws_cloudwatch_log_group.post_orders.arn}:*"
      },
      {
        Action   = "sqs:SendMessage"
        Effect   = "Allow"
        Resource = aws_sqs_queue.orders.arn
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "post_orders" {
  name              = "/aws/lambda/post-orders"
  retention_in_days = 14
}

resource "aws_lambda_function" "post_orders" {
  function_name    = "post-orders"
  role             = aws_iam_role.post_orders.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.post_orders.output_path
  source_code_hash = data.archive_file.post_orders.output_base64sha256
}

resource "aws_lambda_permission" "post_orders" {
  statement_id  = "AllowExecutionFromAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

# Lambda 2: Process orders
data "archive_file" "process_orders" {
  type        = "zip"
  output_path = "process_orders.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

resource "aws_iam_role" "process_orders" {
  name = "process-orders-role"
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

resource "aws_iam_role_policy" "process_orders" {
  name = "process-orders-policy"
  role = aws_iam_role.process_orders.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Effect   = "Allow"
        Resource = "${aws_cloudwatch_log_group.process_orders.arn}:*"
      },
      {
        Action = [
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ]
        Effect   = "Allow"
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Action   = "dynamodb:PutItem"
        Effect   = "Allow"
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Action   = "s3:PutObject"
        Effect   = "Allow"
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "process_orders" {
  name              = "/aws/lambda/process-orders"
  retention_in_days = 14
}

resource "aws_lambda_function" "process_orders" {
  function_name    = "process-orders"
  role             = aws_iam_role.process_orders.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.process_orders.output_path
  source_code_hash = data.archive_file.process_orders.output_base64sha256
}

resource "aws_lambda_event_source_mapping" "process_orders" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.process_orders.arn
}

# Lambda 3: GET /orders/{id}
data "archive_file" "get_order" {
  type        = "zip"
  output_path = "get_order.zip"
  source {
    content  = "def handler(event, context): pass"
    filename = "handler.py"
  }
}

resource "aws_iam_role" "get_order" {
  name = "get-order-role"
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

resource "aws_iam_role_policy" "get_order" {
  name = "get-order-policy"
  role = aws_iam_role.get_order.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Effect   = "Allow"
        Resource = "${aws_cloudwatch_log_group.get_order.arn}:*"
      },
      {
        Action   = "dynamodb:GetItem"
        Effect   = "Allow"
        Resource = aws_dynamodb_table.orders.arn
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/get-order"
  retention_in_days = 14
}

resource "aws_lambda_function" "get_order" {
  function_name    = "get-order"
  role             = aws_iam_role.get_order.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256
}

resource "aws_lambda_permission" "get_order" {
  statement_id  = "AllowExecutionFromAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_order.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}
