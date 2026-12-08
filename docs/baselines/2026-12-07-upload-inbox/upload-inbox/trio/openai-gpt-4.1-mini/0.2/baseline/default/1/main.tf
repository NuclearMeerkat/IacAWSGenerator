terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 4.0"
    }
  }
  required_version = ">= 1.0"
}

provider "aws" {
  region = "eu-west-1"
}

locals {
  project = "upload-service"
  tags = {
    Project = local.project
  }
}

# S3 bucket for upload manifests
resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"
  tags   = merge(local.tags, { Name = "upload-manifests" })
}

# DynamoDB table 'uploads'
resource "aws_dynamodb_table" "uploads" {
  name         = "uploads"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  tags = merge(local.tags, { Name = "uploads" })
}

# SQS queue 'uploads'
resource "aws_sqs_queue" "uploads" {
  name = "uploads"
  tags = merge(local.tags, { Name = "uploads" })
}

# IAM role for API Lambda
resource "aws_iam_role" "api_lambda_role" {
  name = "api-lambda-role"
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
  tags = merge(local.tags, { Name = "api-lambda-role" })
}

resource "aws_iam_role_policy" "api_lambda_policy" {
  name = "api-lambda-policy"
  role = aws_iam_role.api_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect   = "Allow"
        Action   = ["sqs:SendMessage"]
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

# IAM role for SQS Lambda
resource "aws_iam_role" "sqs_lambda_role" {
  name = "sqs-lambda-role"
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
  tags = merge(local.tags, { Name = "sqs-lambda-role" })
}

resource "aws_iam_role_policy" "sqs_lambda_policy" {
  name = "sqs-lambda-policy"
  role = aws_iam_role.sqs_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect   = "Allow"
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"]
        Resource = aws_sqs_queue.uploads.arn
      },
      {
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem", "dynamodb:UpdateItem", "dynamodb:GetItem", "dynamodb:Query"]
        Resource = aws_dynamodb_table.uploads.arn
      },
      {
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.upload_manifests.arn}/*"
      }
    ]
  })
}

# API Lambda function
data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_file = "api_lambda.py"
  output_path = "api_lambda.zip"
}

resource "aws_lambda_function" "api_lambda" {
  function_name = "api-lambda"
  role          = aws_iam_role.api_lambda_role.arn
  handler       = "api_lambda.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  tags = merge(local.tags, { Name = "api-lambda" })
}

resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14
  tags              = merge(local.tags, { Name = "api-lambda-log-group" })
}

# SQS Lambda function
data "archive_file" "sqs_lambda_zip" {
  type        = "zip"
  source_file = "sqs_lambda.py"
  output_path = "sqs_lambda.zip"
}

resource "aws_lambda_function" "sqs_lambda" {
  function_name = "sqs-lambda"
  role          = aws_iam_role.sqs_lambda_role.arn
  handler       = "sqs_lambda.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.sqs_lambda_zip.output_path
  source_code_hash = data.archive_file.sqs_lambda_zip.output_base64sha256

  tags = merge(local.tags, { Name = "sqs-lambda" })
}

resource "aws_cloudwatch_log_group" "sqs_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.sqs_lambda.function_name}"
  retention_in_days = 14
  tags              = merge(local.tags, { Name = "sqs-lambda-log-group" })
}

# Lambda event source mapping for SQS
resource "aws_lambda_event_source_mapping" "sqs_lambda_trigger" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.sqs_lambda.arn
  batch_size       = 10
  enabled          = true
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "upload_api" {
  name = "upload-api"
  tags = merge(local.tags, { Name = "upload-api" })
}

# API Gateway resource for /uploads
resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_rest_api.upload_api.root_resource_id
  path_part   = "uploads"
}

# API Gateway resource for /uploads/{id}
resource "aws_api_gateway_resource" "upload_id" {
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
}

resource "aws_api_gateway_integration" "post_uploads_integration" {
  rest_api_id             = aws_api_gateway_rest_api.upload_api.id
  resource_id             = aws_api_gateway_resource.uploads.id
  http_method             = aws_api_gateway_method.post_uploads.http_method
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

resource "aws_api_gateway_integration" "get_uploads_integration" {
  rest_api_id             = aws_api_gateway_rest_api.upload_api.id
  resource_id             = aws_api_gateway_resource.uploads.id
  http_method             = aws_api_gateway_method.get_uploads.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Method GET /uploads/{id}
resource "aws_api_gateway_method" "get_upload_id" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.upload_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_upload_id_integration" {
  rest_api_id             = aws_api_gateway_rest_api.upload_api.id
  resource_id             = aws_api_gateway_resource.upload_id.id
  http_method             = aws_api_gateway_method.get_upload_id.http_method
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
