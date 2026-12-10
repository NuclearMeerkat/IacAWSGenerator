# Escalation

Outcome: GateFailed

## Remaining issues
- validate main.tf:112 [error] Unsupported argument: Unsupported argument. An argument named "tags" is not expected here.
Advisory findings: 23.

## Last attempt

### main.tf
terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.0"
}

provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "MobilePhotoApp"
    }
  }
}

resource "aws_s3_bucket" "photos" {
  bucket = "mobile-photo-app-photos-bucket"
}

resource "aws_s3_bucket_public_access_block" "photos_block" {
  bucket = aws_s3_bucket.photos.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_versioning" "photos_versioning" {
  bucket = aws_s3_bucket.photos.id

  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photos_sse" {
  bucket = aws_s3_bucket.photos.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_lifecycle_configuration" "photos_lifecycle" {
  bucket = aws_s3_bucket.photos.id

  rule {
    id     = "ExpireOldPhotos"
    status = "Enabled"

    expiration {
      days = 365
    }
  }
}

resource "aws_dynamodb_table" "photos" {
  name         = "MobilePhotoAppPhotos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoId"
  range_key    = "SortKey"

  attribute {
    name = "PhotoId"
    type = "S"
  }

  attribute {
    name = "SortKey"
    type = "S"
  }

  tags = {
    Name = "MobilePhotoAppPhotosTable"
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "MobilePhotoAppUserPool"

  auto_verified_attributes = ["email"]

  password_policy {
    minimum_length    = 8
    require_lowercase = true
    require_numbers   = true
    require_symbols   = false
    require_uppercase = true
  }

  tags = {
    Name = "MobilePhotoAppUserPool"
  }
}

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name         = "MobilePhotoAppUserPoolClient"
  user_pool_id = aws_cognito_user_pool.user_pool.id

  explicit_auth_flows = ["ALLOW_USER_PASSWORD_AUTH", "ALLOW_REFRESH_TOKEN_AUTH", "ALLOW_USER_SRP_AUTH"]

  generate_secret = false

  tags = {
    Name = "MobilePhotoAppUserPoolClient"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "MobilePhotoAppLambdaExecRole"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = "sts:AssumeRole"
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })

  tags = {
    Name = "MobilePhotoAppLambdaExecRole"
  }
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "MobilePhotoAppLambdaPolicy"
  role = aws_iam_role.lambda_exec_role.id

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
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.photos.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.photos.arn
      }
    ]
  })
}

locals {
  lambda_handler_file = "handler.py"
}

data "archive_file" "lambda_zip" {
  type        = "zip"
  source_file = local.lambda_handler_file
  output_path = "lambda_function_payload.zip"
}

resource "aws_lambda_function" "photo_app_lambda" {
  filename         = data.archive_file.lambda_zip.output_path
  function_name    = "MobilePhotoAppLambda"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "handler.lambda_handler"
  runtime          = "python3.9"
  source_code_hash = data.archive_file.lambda_zip.output_base64sha256

  tags = {
    Name = "MobilePhotoAppLambda"
  }
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name        = "MobilePhotoAppAPI"
  description = "API for mobile photo app backend"

  tags = {
    Name = "MobilePhotoAppAPI"
  }
}

resource "aws_api_gateway_resource" "photos_resource" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_resource.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_method" "photos_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_resource.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_resource" "photos_likes_resource" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos_resource.id
  path_part   = "likes"
}

resource "aws_api_gateway_method" "photos_likes_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_likes_resource.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_integration" "photos_get_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos_resource.id
  http_method = aws_api_gateway_method.photos_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_app_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "photos_post_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos_resource.id
  http_method = aws_api_gateway_method.photos_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_app_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "photos_likes_post_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos_likes_resource.id
  http_method = aws_api_gateway_method.photos_likes_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_app_lambda.invoke_arn
}

resource "aws_lambda_permission" "apigw_lambda" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_app_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/*"
}

resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.photos_get_integration,
    aws_api_gateway_integration.photos_post_integration,
    aws_api_gateway_integration.photos_likes_post_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  stage_name    = "prod"
  deployment_id = aws_api_gateway_deployment.photo_api_deployment.id
}

resource "aws_api_gateway_authorizer" "cognito_authorizer" {
  name            = "CognitoAuthorizer"
  rest_api_id     = aws_api_gateway_rest_api.photo_api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

