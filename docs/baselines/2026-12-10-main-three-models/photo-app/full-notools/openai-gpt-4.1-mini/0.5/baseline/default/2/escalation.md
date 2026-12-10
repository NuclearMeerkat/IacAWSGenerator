# Escalation

Outcome: GateFailed

## Remaining issues
- validate main.tf:53 [error] Unsupported argument: Unsupported argument. An argument named "tags" is not expected here.
Advisory findings: 34.

## Last attempt

### main.tf
terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.0.0"
}

provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "MobileAppBackend"
    }
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "mobile-app-user-pool"

  auto_verified_attributes = ["email"]

  password_policy {
    minimum_length    = 8
    require_lowercase = true
    require_numbers   = true
    require_symbols   = false
    require_uppercase = true
  }

  schema {
    name                = "email"
    required            = true
    attribute_data_type = "String"
  }

  tags = {
    Name = "mobile-app-user-pool"
  }
}

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name         = "mobile-app-client"
  user_pool_id = aws_cognito_user_pool.user_pool.id

  explicit_auth_flows = ["ALLOW_USER_SRP_AUTH", "ALLOW_REFRESH_TOKEN_AUTH"]

  prevent_user_existence_errors = "ENABLED"

  tags = {
    Name = "mobile-app-client"
  }
}

resource "random_id" "bucket_suffix" {
  byte_length = 4
}

resource "aws_s3_bucket" "photo_bucket" {
  bucket = "mobile-app-photo-storage-${random_id.bucket_suffix.hex}"

  tags = {
    Name = "mobile-app-photo-storage"
  }
}

resource "aws_s3_bucket_acl" "photo_bucket_acl" {
  bucket = aws_s3_bucket.photo_bucket.id
  acl    = "private"
}

resource "aws_s3_bucket_public_access_block" "photo_bucket_block" {
  bucket = aws_s3_bucket.photo_bucket.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos_table" {
  name         = "mobile-app-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  tags = {
    Name = "mobile-app-photos"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-app-lambda-exec-role"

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
  name = "mobile-app-lambda-policy"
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
        Resource = "${aws_s3_bucket.photo_bucket.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.photos_table.arn
      }
    ]
  })
}

# Lambda function for photo upload processing
resource "aws_lambda_function" "photo_upload" {
  function_name = "photo-upload-function"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.upload"
  runtime       = "python3.9"

  filename         = data.archive_file.photo_upload_zip.output_path
  source_code_hash = data.archive_file.photo_upload_zip.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_bucket.bucket
      PHOTOS_TABLE = aws_dynamodb_table.photos_table.name
    }
  }

  tags = {
    Name = "photo-upload-function"
  }
}

# Lambda function for browsing photos
resource "aws_lambda_function" "photo_browse" {
  function_name = "photo-browse-function"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.browse"
  runtime       = "python3.9"

  filename         = data.archive_file.photo_browse_zip.output_path
  source_code_hash = data.archive_file.photo_browse_zip.output_base64sha256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos_table.name
    }
  }

  tags = {
    Name = "photo-browse-function"
  }
}

# Lambda function for liking photos
resource "aws_lambda_function" "photo_like" {
  function_name = "photo-like-function"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.like"
  runtime       = "python3.9"

  filename         = data.archive_file.photo_like_zip.output_path
  source_code_hash = data.archive_file.photo_like_zip.output_base64sha256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos_table.name
    }
  }

  tags = {
    Name = "photo-like-function"
  }
}

resource "aws_api_gateway_rest_api" "api" {
  name = "mobile-app-api"

  tags = {
    Name = "mobile-app-api"
  }
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_resource" "photo_id" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "{photo_id}"
}

resource "aws_api_gateway_method" "get_photos" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_method" "post_photo" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_method" "post_like" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photo_id.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "get_photos_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.get_photos.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_browse.invoke_arn
}

resource "aws_api_gateway_integration" "post_photo_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.post_photo.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_upload.invoke_arn
}

resource "aws_api_gateway_integration" "post_like_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photo_id.id
  http_method = aws_api_gateway_method.post_like.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_like.invoke_arn
}

resource "aws_lambda_permission" "allow_api_gateway_photo_upload" {
  statement_id  = "AllowAPIGatewayInvokePhotoUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_browse" {
  statement_id  = "AllowAPIGatewayInvokePhotoBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_like" {
  statement_id  = "AllowAPIGatewayInvokePhotoLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos/*"
}

resource "aws_api_gateway_authorizer" "cognito" {
  name            = "CognitoAuthorizer"
  rest_api_id     = aws_api_gateway_rest_api.api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

resource "aws_api_gateway_deployment" "deployment" {
  depends_on = [
    aws_api_gateway_integration.get_photos_integration,
    aws_api_gateway_integration.post_photo_integration,
    aws_api_gateway_integration.post_like_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.api.id
}

# Data archive_file for photo_upload lambda
data "archive_file" "photo_upload_zip" {
  type        = "zip"
  source_dir  = "lambda/photo_upload"
  output_path = "lambda/photo_upload.zip"
}

# Data archive_file for photo_browse lambda
data "archive_file" "photo_browse_zip" {
  type        = "zip"
  source_dir  = "lambda/photo_browse"
  output_path = "lambda/photo_browse.zip"
}

# Data archive_file for photo_like lambda
data "archive_file" "photo_like_zip" {
  type        = "zip"
  source_dir  = "lambda/photo_like"
  output_path = "lambda/photo_like.zip"
}

