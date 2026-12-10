terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.5.0"
}

provider "aws" {
  region = "us-east-1"
  default_tags {
    tags = {
      Project = "mobile-photo-app"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "mobile-photo-app-photo-storage-unique"
}

resource "aws_s3_bucket_acl" "photo_storage_acl" {
  bucket = aws_s3_bucket.photo_storage.id
  acl    = "private"
}

resource "aws_s3_bucket_versioning" "photo_storage_versioning" {
  bucket = aws_s3_bucket.photo_storage.id
  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photo_storage_sse" {
  bucket = aws_s3_bucket.photo_storage.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_public_access_block" "photo_storage_public_access_block" {
  bucket = aws_s3_bucket.photo_storage.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos_likes" {
  name         = "mobile-photo-app-photos-likes"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoID"
  range_key    = "UserID"

  attribute {
    name = "PhotoID"
    type = "S"
  }

  attribute {
    name = "UserID"
    type = "S"
  }

  tags = {
    Name = "PhotosLikesTable"
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "mobile-photo-app-user-pool"

  auto_verified_attributes = ["email"]

  username_attributes = ["email"]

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

resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-app-lambda-exec-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Action = "sts:AssumeRole",
        Effect = "Allow",
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })
}

resource "aws_iam_policy" "lambda_exec_policy" {
  name        = "mobile-photo-app-lambda-exec-policy"
  description = "Lambda execution policy with access to S3, DynamoDB, and Cognito"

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
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = ["${aws_s3_bucket.photo_storage.arn}/*"]
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:DeleteItem",
          "dynamodb:Query"
        ],
        Resource = [aws_dynamodb_table.photos_likes.arn]
      },
      {
        Effect = "Allow",
        Action = [
          "cognito-idp:AdminGetUser",
          "cognito-idp:ListUsers"
        ],
        Resource = [aws_cognito_user_pool.user_pool.arn]
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "lambda_exec_attach" {
  role       = aws_iam_role.lambda_exec_role.name
  policy_arn = aws_iam_policy.lambda_exec_policy.arn
}

data "archive_file" "lambda_package" {
  type        = "zip"
  source_dir  = "./lambda_src"
  output_path = "./lambda_deployment_package.zip"
}

resource "aws_lambda_function" "photo_app_backend" {
  function_name = "mobile-photo-app-backend"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.lambda_package.output_path
  source_code_hash = data.archive_file.lambda_package.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET      = aws_s3_bucket.photo_storage.bucket
      DYNAMODB_TABLE    = aws_dynamodb_table.photos_likes.name
      COGNITO_USER_POOL = aws_cognito_user_pool.user_pool.id
    }
  }

  tags = {
    Name = "PhotoAppBackendLambda"
  }
}

resource "aws_api_gateway_rest_api" "photo_app_api" {
  name        = "mobile-photo-app-api"
  description = "API for mobile photo app backend"

  tags = {
    Name = "PhotoAppAPI"
  }
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
  parent_id   = aws_api_gateway_rest_api.photo_app_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_app_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_get_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.photo_app_api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.photos_get.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_app_backend.invoke_arn
}

resource "aws_lambda_permission" "allow_api_gateway" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_app_backend.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_app_api.execution_arn}/*/*"
}

resource "aws_api_gateway_deployment" "photo_app_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.photos_get_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_app_api.id
}
