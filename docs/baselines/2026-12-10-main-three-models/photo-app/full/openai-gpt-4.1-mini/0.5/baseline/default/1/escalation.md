# Escalation

Outcome: GateFailed

## Remaining issues
- validate main.tf:58 [error] Unsupported block type: Unsupported block type. Blocks of type "key_schema" are not expected here.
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
      Project = "mobile-photo-sharing-backend"
    }
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "photo-sharing-user-pool"
}

resource "aws_s3_bucket" "photo_bucket" {
  bucket = "photo-sharing-app-bucket-unique-123456"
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

resource "aws_s3_bucket_server_side_encryption_configuration" "photo_bucket_sse" {
  bucket = aws_s3_bucket.photo_bucket.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_dynamodb_table" "photo_metadata" {
  name         = "photo-metadata-table"
  billing_mode = "PAY_PER_REQUEST"

  key_schema {
    attribute_name = "PhotoID"
    key_type       = "HASH"
  }

  attribute {
    name = "PhotoID"
    type = "S"
  }

  attribute {
    name = "UserID"
    type = "S"
  }

  attribute {
    name = "LikesCount"
    type = "N"
  }

  global_secondary_index {
    name = "UserID-index"
    key_schema {
      attribute_name = "UserID"
      key_type       = "HASH"
    }
    projection_type = "ALL"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "photo-sharing-lambda-exec-role"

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

resource "aws_iam_policy" "lambda_policy" {
  name        = "photo-sharing-lambda-policy"
  description = "IAM policy for Lambda to access S3, DynamoDB and Cognito"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = ["${aws_s3_bucket.photo_bucket.arn}/*"]
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ],
        Resource = [aws_dynamodb_table.photo_metadata.arn]
      },
      {
        Effect = "Allow",
        Action = [
          "cognito-idp:AdminGetUser",
          "cognito-idp:ListUsers"
        ],
        Resource = [aws_cognito_user_pool.user_pool.arn]
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "lambda_policy_attach" {
  role       = aws_iam_role.lambda_exec_role.name
  policy_arn = aws_iam_policy.lambda_policy.arn
}

resource "aws_lambda_function" "upload_photo" {
  function_name = "upload_photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "upload.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_lambda.output_path
  source_code_hash = data.archive_file.upload_lambda.output_base64sha256
}

resource "aws_lambda_function" "browse_photos" {
  function_name = "browse_photos"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "browse.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_lambda.output_path
  source_code_hash = data.archive_file.browse_lambda.output_base64sha256
}

resource "aws_lambda_function" "like_photo" {
  function_name = "like_photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "like.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.like_lambda.output_path
  source_code_hash = data.archive_file.like_lambda.output_base64sha256
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name        = "photo-sharing-api"
  description = "API for photo sharing app"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "upload_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "upload_post_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.upload_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_method" "browse_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "browse_get_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.browse_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse_photos.invoke_arn
}

resource "aws_api_gateway_resource" "like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "like_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "like_post_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.like.id
  http_method = aws_api_gateway_method.like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

resource "aws_lambda_permission" "upload_api" {
  statement_id  = "AllowExecutionFromAPIGatewayUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "browse_api" {
  statement_id  = "AllowExecutionFromAPIGatewayBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "like_api" {
  statement_id  = "AllowExecutionFromAPIGatewayLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_method.upload_post,
    aws_api_gateway_method.browse_get,
    aws_api_gateway_method.like_post
  ]
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
}

data "archive_file" "upload_lambda" {
  type        = "zip"
  source_dir  = "lambda/upload"
  output_path = "lambda/upload.zip"
}

data "archive_file" "browse_lambda" {
  type        = "zip"
  source_dir  = "lambda/browse"
  output_path = "lambda/browse.zip"
}

data "archive_file" "like_lambda" {
  type        = "zip"
  source_dir  = "lambda/like"
  output_path = "lambda/like.zip"
}

