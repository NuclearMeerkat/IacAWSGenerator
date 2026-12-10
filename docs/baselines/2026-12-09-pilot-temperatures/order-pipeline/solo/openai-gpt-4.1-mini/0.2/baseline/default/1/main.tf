terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.2.0"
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

# SQS queues
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
  tags = {
    Name = "orders-dlq"
  }
}

resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
  tags = {
    Name = "orders"
  }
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

  tags = {
    Name = "orders"
  }
}

# S3 bucket for receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  tags = {
    Name = "order-receipts"
  }
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM roles and policies for Lambdas

# POST /orders Lambda role
resource "aws_iam_role" "post_order_lambda_role" {
  name = "post_order_lambda_role"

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

resource "aws_iam_policy" "post_order_lambda_policy" {
  name = "post_order_lambda_policy"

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
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/post_order_lambda*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_order_lambda_attach" {
  role       = aws_iam_role.post_order_lambda_role.name
  policy_arn = aws_iam_policy.post_order_lambda_policy.arn
}

# PROCESS orders Lambda role
resource "aws_iam_role" "process_order_lambda_role" {
  name = "process_order_lambda_role"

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

resource "aws_iam_policy" "process_order_lambda_policy" {
  name = "process_order_lambda_policy"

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
        Effect   = "Allow",
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/process_order_lambda*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "process_order_lambda_attach" {
  role       = aws_iam_role.process_order_lambda_role.name
  policy_arn = aws_iam_policy.process_order_lambda_policy.arn
}

# GET /orders/{id} Lambda role
resource "aws_iam_role" "get_order_lambda_role" {
  name = "get_order_lambda_role"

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

resource "aws_iam_policy" "get_order_lambda_policy" {
  name = "get_order_lambda_policy"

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
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/get_order_lambda*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_order_lambda_attach" {
  role       = aws_iam_role.get_order_lambda_role.name
  policy_arn = aws_iam_policy.get_order_lambda_policy.arn
}

# Lambda functions

data "archive_file" "post_order_lambda_zip" {
  type        = "zip"
  source_file = "post_order.py"
  output_path = "post_order.zip"
}

resource "aws_lambda_function" "post_order_lambda" {
  function_name = "post_order_lambda"
  runtime       = "python3.12"
  handler       = "post_order.handler"
  role          = aws_iam_role.post_order_lambda_role.arn

  filename         = data.archive_file.post_order_lambda_zip.output_path
  source_code_hash = data.archive_file.post_order_lambda_zip.output_base64sha256

  environment {
    variables = {
      SQS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }
}


data "archive_file" "process_order_lambda_zip" {
  type        = "zip"
  source_file = "process_order.py"
  output_path = "process_order.zip"
}

resource "aws_lambda_function" "process_order_lambda" {
  function_name = "process_order_lambda"
  runtime       = "python3.12"
  handler       = "process_order.handler"
  role          = aws_iam_role.process_order_lambda_role.arn

  filename         = data.archive_file.process_order_lambda_zip.output_path
  source_code_hash = data.archive_file.process_order_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE_NAME = aws_dynamodb_table.orders.name
      S3_BUCKET      = aws_s3_bucket.order_receipts.bucket
    }
  }

  # Event source mapping for SQS
  depends_on = [aws_lambda_function.process_order_lambda]
}

resource "aws_lambda_event_source_mapping" "orders_sqs_event" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.process_order_lambda.arn
  batch_size                         = 10
  enabled                            = true
  maximum_batching_window_in_seconds = 10
}


data "archive_file" "get_order_lambda_zip" {
  type        = "zip"
  source_file = "get_order.py"
  output_path = "get_order.zip"
}

resource "aws_lambda_function" "get_order_lambda" {
  function_name = "get_order_lambda"
  runtime       = "python3.12"
  handler       = "get_order.handler"
  role          = aws_iam_role.get_order_lambda_role.arn

  filename         = data.archive_file.get_order_lambda_zip.output_path
  source_code_hash = data.archive_file.get_order_lambda_zip.output_base64sha256
}

# CloudWatch log groups with 14 days retention
resource "aws_cloudwatch_log_group" "post_order_lambda_log_group" {
  name              = "/aws/lambda/post_order_lambda"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "process_order_lambda_log_group" {
  name              = "/aws/lambda/process_order_lambda"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_order_lambda_log_group" {
  name              = "/aws/lambda/get_order_lambda"
  retention_in_days = 14
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "order_api" {
  name = "order-api"
}

resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_rest_api.order_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "orders_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

# POST /orders method
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  resource_id = aws_api_gateway_resource.orders_resource.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_order_lambda.invoke_arn
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.orders_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_id_lambda" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  resource_id = aws_api_gateway_resource.orders_id_resource.id
  http_method = aws_api_gateway_method.get_orders_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_order_lambda.invoke_arn
}

# Permissions for API Gateway to invoke Lambdas
resource "aws_lambda_permission" "allow_api_gateway_post_order" {
  statement_id  = "AllowAPIGatewayInvokePostOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_order_lambda.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "allow_api_gateway_get_order" {
  statement_id  = "AllowAPIGatewayInvokeGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_order_lambda.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/GET/orders/*"
}

# Deployment and stage
resource "aws_api_gateway_deployment" "order_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_orders_id_lambda
  ]
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  stage_name  = "prod"
}
