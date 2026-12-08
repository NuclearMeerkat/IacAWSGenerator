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

resource "aws_sqs_queue" "uploads" {
  name = "uploads"

  tags = {
    Name    = "uploads"
    Project = "upload-system"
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
    Project = "upload-system"
  }
}

resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"
}

resource "aws_iam_role" "api_lambda_role" {
  name = "api_lambda_role"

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

  tags = {
    Name    = "api_lambda_role"
    Project = "upload-system"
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
        Effect = "Allow",
        Action = [
          "sqs:SendMessage"
        ],
        Resource = aws_sqs_queue.uploads.arn
      }
    ]
  })
}

resource "aws_iam_role" "queue_lambda_role" {
  name = "queue_lambda_role"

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

  tags = {
    Name    = "queue_lambda_role"
    Project = "upload-system"
  }
}

resource "aws_iam_role_policy" "queue_lambda_policy" {
  name = "queue_lambda_policy"
  role = aws_iam_role.queue_lambda_role.id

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

resource "aws_lambda_function" "api_lambda" {
  function_name = "api_lambda"
  runtime       = "python3.9"
  role          = aws_iam_role.api_lambda_role.arn
  handler       = "api_lambda.handler"

  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  environment {
    variables = {
      UPLOADS_QUEUE_URL = aws_sqs_queue.uploads.id
    }
  }

  tags = {
    Name    = "api_lambda"
    Project = "upload-system"
  }
}

resource "aws_lambda_function" "queue_lambda" {
  function_name = "queue_lambda"
  runtime       = "python3.9"
  role          = aws_iam_role.queue_lambda_role.arn
  handler       = "queue_lambda.handler"

  filename         = data.archive_file.queue_lambda_zip.output_path
  source_code_hash = data.archive_file.queue_lambda_zip.output_base64sha256

  tags = {
    Name    = "queue_lambda"
    Project = "upload-system"
  }
}

resource "aws_lambda_event_source_mapping" "queue_lambda_sqs" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.queue_lambda.arn
  batch_size       = 10
  enabled          = true
}

resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.api_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "api_lambda_log_group"
    Project = "upload-system"
  }
}

resource "aws_cloudwatch_log_group" "queue_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.queue_lambda.function_name}"
  retention_in_days = 14

  tags = {
    Name    = "queue_lambda_log_group"
    Project = "upload-system"
  }
}

resource "aws_api_gateway_rest_api" "upload_api" {
  name        = "upload_api"
  description = "REST API for uploads"

  tags = {
    Name    = "upload_api"
    Project = "upload-system"
  }
}

resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_rest_api.upload_api.root_resource_id
  path_part   = "uploads"
}

resource "aws_api_gateway_resource" "upload_id" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_resource.uploads.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "get_upload_id" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.upload_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "get_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "get_upload_id_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.upload_id.id
  http_method = aws_api_gateway_method.get_upload_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_lambda_permission" "api_gateway_invoke" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.upload_api.execution_arn}/*/*"
}

resource "aws_api_gateway_deployment" "upload_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_uploads_lambda,
    aws_api_gateway_integration.get_uploads_lambda,
    aws_api_gateway_integration.get_upload_id_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  stage_name  = "prod"
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  stage_name    = aws_api_gateway_deployment.upload_api_deployment.stage_name
  deployment_id = aws_api_gateway_deployment.upload_api_deployment.id
}

# Data archive_file for api_lambda
data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_dir  = "./api_lambda_src"
  output_path = "./api_lambda.zip"
}

# Data archive_file for queue_lambda
data "archive_file" "queue_lambda_zip" {
  type        = "zip"
  source_dir  = "./queue_lambda_src"
  output_path = "./queue_lambda.zip"
}
