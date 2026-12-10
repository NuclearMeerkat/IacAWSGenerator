terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.0"
    }
  }
}

provider "aws" {
  region = "us-east-1"
  default_tags {
    tags = {
      Project = "photo-sharing-app"
    }
  }
}

# S3 Bucket for Photos
resource "aws_s3_bucket" "photos" {
  bucket_prefix = "photo-sharing-app-photos-"
}

resource "aws_s3_bucket_public_access_block" "photos_block" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# DynamoDB Table for Metadata and Likes
resource "aws_dynamodb_table" "app_data" {
  name         = "photo-sharing-app-data"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  point_in_time_recovery {
    enabled = true
  }
}

# Cognito User Pool
resource "aws_cognito_user_pool" "users" {
  name = "photo-sharing-users"
}

# IAM Role and Policy for Lambdas
resource "aws_iam_role" "lambda_exec" {
  name = "photo_sharing_lambda_exec"
  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "photo_sharing_lambda_policy"
  role = aws_iam_role.lambda_exec.id
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = [
          "s3:PutObject",
          "s3:GetObject"
        ]
        Effect   = "Allow"
        Resource = "${aws_s3_bucket.photos.arn}/*"
      },
      {
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:Scan",
          "dynamodb:UpdateItem"
        ]
        Effect   = "Allow"
        Resource = aws_dynamodb_table.app_data.arn
      },
      {
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Effect   = "Allow"
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# Lambda Functions
data "archive_file" "upload_zip" {
  type        = "zip"
  output_path = "${path.module}/upload.zip"
  source_file = "${path.module}/upload.py"
}

resource "aws_lambda_function" "upload" {
  function_name    = "photo_sharing_upload"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "upload.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.upload_zip.output_path
  source_code_hash = data.archive_file.upload_zip.output_base64sha256
  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photos.id
      TABLE_NAME  = aws_dynamodb_table.app_data.name
    }
  }
}

data "archive_file" "browse_zip" {
  type        = "zip"
  output_path = "${path.module}/browse.zip"
  source_file = "${path.module}/browse.py"
}

resource "aws_lambda_function" "browse" {
  function_name    = "photo_sharing_browse"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "browse.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.browse_zip.output_path
  source_code_hash = data.archive_file.browse_zip.output_base64sha256
  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photos.id
      TABLE_NAME  = aws_dynamodb_table.app_data.name
    }
  }
}

data "archive_file" "like_zip" {
  type        = "zip"
  output_path = "${path.module}/like.zip"
  source_file = "${path.module}/like.py"
}

resource "aws_lambda_function" "like" {
  function_name    = "photo_sharing_like"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "like.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.like_zip.output_path
  source_code_hash = data.archive_file.like_zip.output_base64sha256
  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.app_data.name
    }
  }
}

# API Gateway
resource "aws_api_gateway_rest_api" "api" {
  name = "photo-sharing-api"
}

resource "aws_api_gateway_authorizer" "cognito" {
  name          = "cognito_authorizer"
  type          = "COGNITO_USER_POOLS"
  rest_api_id   = aws_api_gateway_rest_api.api.id
  provider_arns = [aws_cognito_user_pool.users.arn]
}

# Upload Endpoint
resource "aws_api_gateway_resource" "upload" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "upload"
}

resource "aws_api_gateway_method" "upload_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.upload.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "upload_integration" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.upload.id
  http_method             = aws_api_gateway_method.upload_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload.invoke_arn
}

# Browse Endpoint
resource "aws_api_gateway_resource" "browse" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "browse"
}

resource "aws_api_gateway_method" "browse_get" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.browse.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "browse_integration" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.browse.id
  http_method             = aws_api_gateway_method.browse_get.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse.invoke_arn
}

# Like Endpoint
resource "aws_api_gateway_resource" "like" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "like"
}

resource "aws_api_gateway_method" "like_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.like.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "like_integration" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.like.id
  http_method             = aws_api_gateway_method.like_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like.invoke_arn
}

# Deployment
resource "aws_api_gateway_deployment" "api_deployment" {
  rest_api_id = aws_api_gateway_rest_api.api.id

  depends_on = [
    aws_api_gateway_integration.upload_integration,
    aws_api_gateway_integration.browse_integration,
    aws_api_gateway_integration.like_integration
  ]
}

# Lambda Permissions for API Gateway
resource "aws_lambda_permission" "apigw_upload" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "apigw_browse" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "apigw_like" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}
