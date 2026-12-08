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

resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"

  tags = {
    Name    = "upload-manifests"
    Project = "upload-project"
  }
}

resource "aws_dynamodb_table" "uploads" {
  name         = "uploads"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  tags = {
    Name    = "uploads"
    Project = "upload-project"
  }
}

resource "aws_sqs_queue" "uploads" {
  name = "uploads"

  tags = {
    Name    = "uploads"
    Project = "upload-project"
  }
}

# Lambda for API handling
resource "aws_iam_role" "api_lambda_role" {
  name = "api_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })

  tags = {
    Name    = "api_lambda_role"
    Project = "upload-project"
  }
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
        Effect   = "Allow",
        Action   = "sqs:SendMessage",
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

resource "aws_lambda_function" "api_lambda" {
  function_name = "api_lambda"
  role          = aws_iam_role.api_lambda_role.arn
  handler       = "api_lambda.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  tags = {
    Name    = "api_lambda"
    Project = "upload-project"
  }
}

# Lambda for SQS processing
resource "aws_iam_role" "sqs_lambda_role" {
  name = "sqs_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })

  tags = {
    Name    = "sqs_lambda_role"
    Project = "upload-project"
  }
}

resource "aws_iam_role_policy" "sqs_lambda_policy" {
  name = "sqs_lambda_policy"
  role = aws_iam_role.sqs_lambda_role.id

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
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:GetItem"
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

resource "aws_lambda_function" "sqs_lambda" {
  function_name = "sqs_lambda"
  role          = aws_iam_role.sqs_lambda_role.arn
  handler       = "sqs_lambda.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.sqs_lambda_zip.output_path
  source_code_hash = data.archive_file.sqs_lambda_zip.output_base64sha256

  tags = {
    Name    = "sqs_lambda"
    Project = "upload-project"
  }
}

resource "aws_lambda_event_source_mapping" "sqs_lambda_trigger" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.sqs_lambda.arn
  batch_size       = 10
  enabled          = true
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "uploads_api" {
  name = "uploads_api"

  tags = {
    Name    = "uploads_api"
    Project = "upload-project"
  }
}

resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  parent_id   = aws_api_gateway_rest_api.uploads_api.root_resource_id
  path_part   = "uploads"
}

resource "aws_api_gateway_resource" "uploads_id" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  parent_id   = aws_api_gateway_resource.uploads.id
  path_part   = "{id}"
}

# Methods and integrations for POST /uploads
resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Methods and integrations for GET /uploads
resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Methods and integrations for GET /uploads/{id}
resource "aws_api_gateway_method" "get_uploads_id" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_uploads_id_lambda" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads_id.id
  http_method = aws_api_gateway_method.get_uploads_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Permissions for API Gateway to invoke Lambda
resource "aws_lambda_permission" "api_gateway_invoke" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.uploads_api.execution_arn}/*/*"
}

# Permissions for SQS to invoke Lambda
resource "aws_lambda_permission" "sqs_invoke" {
  statement_id  = "AllowSQSInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.sqs_lambda.function_name
  principal     = "sqs.amazonaws.com"
  source_arn    = aws_sqs_queue.uploads.arn
}

# Log groups for Lambdas
resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "api_lambda_log_group"
    Project = "upload-project"
  }
}

resource "aws_cloudwatch_log_group" "sqs_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.sqs_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "sqs_lambda_log_group"
    Project = "upload-project"
  }
}

# Data archive for api_lambda
data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_file = "api_lambda.py"
  output_path = "api_lambda.zip"
}

# Data archive for sqs_lambda
data "archive_file" "sqs_lambda_zip" {
  type        = "zip"
  source_file = "sqs_lambda.py"
  output_path = "sqs_lambda.zip"
}
