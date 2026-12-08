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

# SQS queue named 'uploads'
resource "aws_sqs_queue" "uploads" {
  name = "uploads"

  tags = {
    Name    = "uploads"
    Project = "upload-service"
  }
}

# DynamoDB table named 'uploads' with 'id' as partition key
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
    Project = "upload-service"
  }
}

# S3 bucket named 'upload-manifests'
resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"

  tags = {
    Name    = "upload-manifests"
    Project = "upload-service"
  }
}

resource "aws_s3_bucket_public_access_block" "upload_manifests_block" {
  bucket = aws_s3_bucket.upload_manifests.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM role for API Lambda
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
    Project = "upload-service"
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
        Action   = ["sqs:SendMessage"],
        Resource = aws_sqs_queue.uploads.arn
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
  function_name = "api_lambda"
  role          = aws_iam_role.api_lambda_role.arn
  handler       = "api_lambda.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  tags = {
    Name    = "api_lambda"
    Project = "upload-service"
  }
}

# IAM role for SQS-triggered Lambda
resource "aws_iam_role" "processor_lambda_role" {
  name = "processor_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })

  tags = {
    Name    = "processor_lambda_role"
    Project = "upload-service"
  }
}

resource "aws_iam_role_policy" "processor_lambda_policy" {
  name = "processor_lambda_policy"
  role = aws_iam_role.processor_lambda_role.id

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
        Action   = ["dynamodb:PutItem", "dynamodb:UpdateItem", "dynamodb:GetItem"],
        Resource = aws_dynamodb_table.uploads.arn
      },
      {
        Effect   = "Allow",
        Action   = ["s3:PutObject"],
        Resource = "${aws_s3_bucket.upload_manifests.arn}/*"
      },
      {
        Effect   = "Allow",
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"],
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

# Processor Lambda function
data "archive_file" "processor_lambda_zip" {
  type        = "zip"
  source_file = "processor_lambda.py"
  output_path = "processor_lambda.zip"
}

resource "aws_lambda_function" "processor_lambda" {
  function_name = "processor_lambda"
  role          = aws_iam_role.processor_lambda_role.arn
  handler       = "processor_lambda.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.processor_lambda_zip.output_path
  source_code_hash = data.archive_file.processor_lambda_zip.output_base64sha256

  tags = {
    Name    = "processor_lambda"
    Project = "upload-service"
  }
}

# Lambda event source mapping for SQS trigger
resource "aws_lambda_event_source_mapping" "processor_lambda_sqs" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.processor_lambda.arn
  batch_size       = 10
  enabled          = true
}

# CloudWatch Log Group for API Lambda
resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "api_lambda_log_group"
    Project = "upload-service"
  }
}

# CloudWatch Log Group for Processor Lambda
resource "aws_cloudwatch_log_group" "processor_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.processor_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "processor_lambda_log_group"
    Project = "upload-service"
  }
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "uploads_api" {
  name        = "uploads_api"
  description = "REST API for uploads"

  tags = {
    Name    = "uploads_api"
    Project = "upload-service"
  }
}

# Root resource id
data "aws_api_gateway_resource" "root" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  path        = "/"
}

# /uploads resource
resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  parent_id   = data.aws_api_gateway_resource.root.id
  path_part   = "uploads"
}

# /uploads/{id} resource
resource "aws_api_gateway_resource" "uploads_id" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  parent_id   = aws_api_gateway_resource.uploads.id
  path_part   = "{id}"
}

# IAM role for API Gateway to invoke Lambda
resource "aws_iam_role" "apigw_invoke_lambda_role" {
  name = "apigw_invoke_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect    = "Allow",
      Principal = { Service = "apigateway.amazonaws.com" },
      Action    = "sts:AssumeRole"
    }]
  })

  tags = {
    Name    = "apigw_invoke_lambda_role"
    Project = "upload-service"
  }
}

resource "aws_iam_role_policy" "apigw_invoke_lambda_policy" {
  name = "apigw_invoke_lambda_policy"
  role = aws_iam_role.apigw_invoke_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect   = "Allow",
      Action   = "lambda:InvokeFunction",
      Resource = aws_lambda_function.api_lambda.arn
    }]
  })
}

# Method POST /uploads
resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_uploads_integration" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
  credentials             = aws_iam_role.apigw_invoke_lambda_role.arn
}

resource "aws_api_gateway_method_response" "post_uploads_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method
  status_code = "200"
}

resource "aws_api_gateway_integration_response" "post_uploads_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method
  status_code = aws_api_gateway_method_response.post_uploads_200.status_code
}

# Method GET /uploads
resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_uploads_integration" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
  credentials             = aws_iam_role.apigw_invoke_lambda_role.arn
}

resource "aws_api_gateway_method_response" "get_uploads_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method
  status_code = "200"
}

resource "aws_api_gateway_integration_response" "get_uploads_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method
  status_code = aws_api_gateway_method_response.get_uploads_200.status_code
}

# Method GET /uploads/{id}
resource "aws_api_gateway_method" "get_uploads_id" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_uploads_id_integration" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads_id.id
  http_method = aws_api_gateway_method.get_uploads_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
  credentials             = aws_iam_role.apigw_invoke_lambda_role.arn
}

resource "aws_api_gateway_method_response" "get_uploads_id_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads_id.id
  http_method = aws_api_gateway_method.get_uploads_id.http_method
  status_code = "200"
}

resource "aws_api_gateway_integration_response" "get_uploads_id_200" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads_id.id
  http_method = aws_api_gateway_method.get_uploads_id.http_method
  status_code = aws_api_gateway_method_response.get_uploads_id_200.status_code
}

# Deployment and stage
resource "aws_api_gateway_deployment" "uploads_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_uploads_integration,
    aws_api_gateway_integration.get_uploads_integration,
    aws_api_gateway_integration.get_uploads_id_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  stage_name  = "prod"
}
