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
}

# SQS queue named uploads
resource "aws_sqs_queue" "uploads" {
  name = "uploads"

  tags = {
    Name    = "uploads"
    Project = local.project
  }
}

# DynamoDB table named uploads
resource "aws_dynamodb_table" "uploads" {
  name         = "uploads"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  attribute {
    name = "fileName"
    type = "S"
  }

  attribute {
    name = "contentType"
    type = "S"
  }

  attribute {
    name = "status"
    type = "S"
  }

  tags = {
    Name    = "uploads"
    Project = local.project
  }
}

# S3 bucket named upload-manifests
resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"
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
    Project = local.project
  }
}

resource "aws_iam_policy" "api_lambda_policy" {
  name = "api_lambda_policy"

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
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/api_lambda*"
      },
      {
        Effect   = "Allow",
        Action   = ["sqs:SendMessage"],
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "api_lambda_attach" {
  role       = aws_iam_role.api_lambda_role.name
  policy_arn = aws_iam_policy.api_lambda_policy.arn
}

# IAM role for worker Lambda
resource "aws_iam_role" "worker_lambda_role" {
  name = "worker_lambda_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })

  tags = {
    Name    = "worker_lambda_role"
    Project = local.project
  }
}

resource "aws_iam_policy" "worker_lambda_policy" {
  name = "worker_lambda_policy"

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
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/worker_lambda*"
      },
      {
        Effect   = "Allow",
        Action   = ["dynamodb:PutItem"],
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

resource "aws_iam_role_policy_attachment" "worker_lambda_attach" {
  role       = aws_iam_role.worker_lambda_role.name
  policy_arn = aws_iam_policy.worker_lambda_policy.arn
}

# API Lambda source code
data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_file = "api_lambda.py"
  output_path = "api_lambda.zip"
}

resource "aws_lambda_function" "api_lambda" {
  function_name = "api_lambda"
  handler       = "api_lambda.handler"
  runtime       = "python3.9"
  role          = aws_iam_role.api_lambda_role.arn

  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  environment {
    variables = {
      UPLOADS_QUEUE_URL = aws_sqs_queue.uploads.id
    }
  }

  tags = {
    Name    = "api_lambda"
    Project = local.project
  }
}

resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "api_lambda_log_group"
    Project = local.project
  }
}

# Worker Lambda source code
data "archive_file" "worker_lambda_zip" {
  type        = "zip"
  source_file = "worker_lambda.py"
  output_path = "worker_lambda.zip"
}

resource "aws_lambda_function" "worker_lambda" {
  function_name = "worker_lambda"
  handler       = "worker_lambda.handler"
  runtime       = "python3.9"
  role          = aws_iam_role.worker_lambda_role.arn

  filename         = data.archive_file.worker_lambda_zip.output_path
  source_code_hash = data.archive_file.worker_lambda_zip.output_base64sha256

  tags = {
    Name    = "worker_lambda"
    Project = local.project
  }
}

resource "aws_cloudwatch_log_group" "worker_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.worker_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "worker_lambda_log_group"
    Project = local.project
  }
}

# Lambda event source mapping for worker Lambda triggered by uploads queue
resource "aws_lambda_event_source_mapping" "worker_lambda_sqs" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.worker_lambda.arn
  batch_size       = 10
  enabled          = true
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "uploads_api" {
  name = "uploads-api"

  tags = {
    Name    = "uploads-api"
    Project = local.project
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

# Method POST /uploads
resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
}

# Method GET /uploads
resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

# Method GET /uploads/{id}
resource "aws_api_gateway_method" "get_uploads_id" {
  rest_api_id   = aws_api_gateway_rest_api.uploads_api.id
  resource_id   = aws_api_gateway_resource.uploads_id.id
  http_method   = "GET"
  authorization = "NONE"
}

# Integration POST /uploads
resource "aws_api_gateway_integration" "post_uploads" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Integration GET /uploads
resource "aws_api_gateway_integration" "get_uploads" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

# Integration GET /uploads/{id}
resource "aws_api_gateway_integration" "get_uploads_id" {
  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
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
  source_arn    = "${aws_api_gateway_rest_api.uploads_api.execution_arn}/*/*"
}

# Deployment and stage
resource "aws_api_gateway_deployment" "uploads_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_uploads,
    aws_api_gateway_integration.get_uploads,
    aws_api_gateway_integration.get_uploads_id
  ]

  rest_api_id = aws_api_gateway_rest_api.uploads_api.id
  stage_name  = "prod"
}
