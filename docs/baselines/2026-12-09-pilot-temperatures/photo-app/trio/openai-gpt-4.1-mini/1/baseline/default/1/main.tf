terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
}

provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "PhotoSharingApp"
    }
  }
}

# Cognito User Pool for user authentication
resource "aws_cognito_user_pool" "photo_app_pool" {
  name = "photo-app-user-pool"

  auto_verified_attributes = ["email"]

  password_policy {
    minimum_length    = 8
    require_lowercase = true
    require_numbers   = true
    require_symbols   = false
    require_uppercase = true
  }
}

# S3 Bucket for photo storage
resource "aws_s3_bucket" "photo_storage" {
  bucket = "photo-sharing-app-storage-${random_id.bucket_suffix.hex}"

  acl = "private"

  tags = {
    Name = "photo-storage"
  }
}

resource "random_id" "bucket_suffix" {
  byte_length = 4
}

resource "aws_s3_bucket_public_access_block" "photo_storage_block" {
  bucket = aws_s3_bucket.photo_storage.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# DynamoDB table for photo metadata and likes
resource "aws_dynamodb_table" "photos_metadata" {
  name         = "PhotoMetadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  # GSI to query photos by uploader or likes if later desired could be added but not requested

  tags = {
    Name = "photo-metadata"
  }
}

# IAM role and policy for Lambda execution, least privilege for accesses
resource "aws_iam_role" "lambda_exec_role" {
  name = "photo_app_lambda_exec_role"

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
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "photo_app_lambda_policy"
  role = aws_iam_role.lambda_exec_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:Query",
          "dynamodb:UpdateItem"
        ]
        Resource = aws_dynamodb_table.photos_metadata.arn
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.photo_storage.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# S3 bucket policy not declared, keeping bucket private per requirements

# Lambda functions for backend logic
# We'll create 3 lambdas:
# 1. UploadPhotoHandler
# 2. ListPhotosHandler
# 3. LikePhotoHandler

resource "aws_lambda_function" "upload_photo" {
  function_name = "uploadPhotoHandler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.upload_photo"

  filename         = data.archive_file.upload_photo_lambda.output_path
  source_code_hash = data.archive_file.upload_photo_lambda.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET   = aws_s3_bucket.photo_storage.bucket
      METADATA_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }
}

data "archive_file" "upload_photo_lambda" {
  type        = "zip"
  source_file = "upload_photo_handler.py"
  output_path = "./upload_photo_handler.zip"
}

resource "aws_lambda_function" "list_photos" {
  function_name = "listPhotosHandler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.list_photos"

  filename         = data.archive_file.list_photos_lambda.output_path
  source_code_hash = data.archive_file.list_photos_lambda.output_base64sha256

  environment {
    variables = {
      METADATA_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }
}

data "archive_file" "list_photos_lambda" {
  type        = "zip"
  source_file = "list_photos_handler.py"
  output_path = "./list_photos_handler.zip"
}

resource "aws_lambda_function" "like_photo" {
  function_name = "likePhotoHandler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.like_photo"

  filename         = data.archive_file.like_photo_lambda.output_path
  source_code_hash = data.archive_file.like_photo_lambda.output_base64sha256

  environment {
    variables = {
      METADATA_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }
}

data "archive_file" "like_photo_lambda" {
  type        = "zip"
  source_file = "like_photo_handler.py"
  output_path = "./like_photo_handler.zip"
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "photo_app_api" {
  name = "photo-app-api"
}

# Root resource ID is from api root
resource "aws_api_gateway_resource" "photos_resource" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  parent_id   = aws_api_gateway_rest_api.photo_app_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_resource" "photo_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  parent_id   = aws_api_gateway_resource.photos_resource.id
  path_part   = "{photo_id}"
}

# Methods and integrations
resource "aws_api_gateway_method" "get_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_app_api.id
  resource_id   = aws_api_gateway_resource.photos_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_photos_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  resource_id = aws_api_gateway_resource.photos_resource.id
  http_method = aws_api_gateway_method.get_photos.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.list_photos.invoke_arn
}

resource "aws_api_gateway_method" "post_photo" {
  rest_api_id   = aws_api_gateway_rest_api.photo_app_api.id
  resource_id   = aws_api_gateway_resource.photos_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_photo_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  resource_id = aws_api_gateway_resource.photos_resource.id
  http_method = aws_api_gateway_method.post_photo.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_method" "post_like" {
  rest_api_id   = aws_api_gateway_rest_api.photo_app_api.id
  resource_id   = aws_api_gateway_resource.photo_id_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_like_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  resource_id = aws_api_gateway_resource.photo_id_resource.id
  http_method = aws_api_gateway_method.post_like.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

# Lambda permissions for API Gateway
resource "aws_lambda_permission" "allow_api_gateway_upload" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_app_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_list" {
  statement_id  = "AllowAPIGatewayInvokeList"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.list_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_app_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_like" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_app_api.execution_arn}/*/POST/photos/*"
}

# Deployment of API Gateway
resource "aws_api_gateway_deployment" "photo_app_deployment" {
  depends_on = [
    aws_api_gateway_integration.get_photos_integration,
    aws_api_gateway_integration.post_photo_integration,
    aws_api_gateway_integration.post_like_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  stage_name  = "prod"
}
