terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 4.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.2"
    }
  }
  required_version = ">= 1.3.0"
}

provider "aws" {
  region = "eu-west-1"
}

locals {
  project            = "upload-inbox"
  lambda_runtime     = "python3.9"
  lambda_timeout     = 10
  lambda_memory_size = 128
  tags = {
    Project = local.project
  }
}

# SQS queue uploads
resource "aws_sqs_queue" "uploads" {
  name = "uploads"
  tags = merge({ Name = "uploads" }, local.tags)
}

# DynamoDB table uploads
resource "aws_dynamodb_table" "uploads" {
  name         = "uploads"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  tags = merge({ Name = "uploads" }, local.tags)
}

# S3 bucket upload-manifests
resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"
  tags   = merge({ Name = "upload-manifests" }, local.tags)
}

# IAM role for API Lambda
resource "aws_iam_role" "api_lambda_role" {
  name = "api_lambda_role"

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

  tags = merge({ Name = "api_lambda_role" }, local.tags)
}

resource "aws_iam_role_policy" "api_lambda_policy" {
  name = "api_lambda_policy"
  role = aws_iam_role.api_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect = "Allow",
        Action = [
          "sqs:SendMessage"
        ],
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

# IAM role for worker Lambda
resource "aws_iam_role" "worker_lambda_role" {
  name = "worker_lambda_role"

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

  tags = merge({ Name = "worker_lambda_role" }, local.tags)
}

resource "aws_iam_role_policy" "worker_lambda_policy" {
  name = "worker_lambda_policy"
  role = aws_iam_role.worker_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect = "Allow",
        Action = [
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ],
        Resource = aws_sqs_queue.uploads.arn
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:GetItem",
          "dynamodb:Query"
        ],
        Resource = aws_dynamodb_table.uploads.arn
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject"
        ],
        Resource = "${aws_s3_bucket.upload_manifests.arn}/*"
      }
    ]
  })
}

# API Lambda source and archive
data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_file = "api_lambda.py"
  output_path = "api_lambda.zip"
}

resource "aws_lambda_function" "api_lambda" {
  function_name    = "upload_inbox_api"
  role             = aws_iam_role.api_lambda_role.arn
  handler          = "api_lambda.handler"
  runtime          = local.lambda_runtime
  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256
  timeout          = local.lambda_timeout
  memory_size      = local.lambda_memory_size
  tags             = merge({ Name = "upload_inbox_api" }, local.tags)
}

# Worker Lambda source and archive
data "archive_file" "worker_lambda_zip" {
  type        = "zip"
  source_file = "worker_lambda.py"
  output_path = "worker_lambda.zip"
}

resource "aws_lambda_function" "worker_lambda" {
  function_name    = "upload_inbox_worker"
  role             = aws_iam_role.worker_lambda_role.arn
  handler          = "worker_lambda.handler"
  runtime          = local.lambda_runtime
  filename         = data.archive_file.worker_lambda_zip.output_path
  source_code_hash = data.archive_file.worker_lambda_zip.output_base64sha256
  timeout          = local.lambda_timeout
  memory_size      = local.lambda_memory_size
  tags             = merge({ Name = "upload_inbox_worker" }, local.tags)
}

# Event source mapping from SQS queue to worker Lambda
resource "aws_lambda_event_source_mapping" "worker_lambda_sqs" {
  event_source_arn  = aws_sqs_queue.uploads.arn
  function_name     = aws_lambda_function.worker_lambda.arn
  starting_position = "LATEST"
}

# CloudWatch log groups for Lambdas
resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14
  tags              = merge({ Name = "api_lambda_log_group" }, local.tags)
}

resource "aws_cloudwatch_log_group" "worker_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.worker_lambda.function_name}"
  retention_in_days = 14
  tags              = merge({ Name = "worker_lambda_log_group" }, local.tags)
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "upload_api" {
  name = "upload_inbox_api"
  endpoint_configuration {
    types = ["REGIONAL"]
  }
  tags = merge({ Name = "upload_inbox_api" }, local.tags)
}

# Resource /uploads
resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_rest_api.upload_api.root_resource_id
  path_part   = "uploads"
}

# Resource /uploads/{id}
resource "aws_api_gateway_resource" "uploads_id" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_resource.uploads.id
  path_part   = "{id}"
}

# Method POST /uploads
resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
  request_models = {
    "application/json" = "Empty"
  }
}

# Integration POST /uploads
resource "aws_api_gateway_integration" "post_uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Method GET /uploads
resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration GET /uploads
resource "aws_api_gateway_integration" "get_uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Method GET /uploads/{id}
resource "aws_api_gateway_method" "get_uploads_id" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads_id.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration GET /uploads/{id}
resource "aws_api_gateway_integration" "get_uploads_id" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads_id.id
  http_method = aws_api_gateway_method.get_uploads_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Permission for API Gateway to invoke API Lambda
resource "aws_lambda_permission" "api_gateway_invoke" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.upload_api.execution_arn}/*/*"
}

# Permission for SQS to invoke worker Lambda
resource "aws_lambda_permission" "sqs_invoke_worker" {
  statement_id  = "AllowSQSTrigger"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.worker_lambda.function_name
  principal     = "sqs.amazonaws.com"
  source_arn    = aws_sqs_queue.uploads.arn
}
