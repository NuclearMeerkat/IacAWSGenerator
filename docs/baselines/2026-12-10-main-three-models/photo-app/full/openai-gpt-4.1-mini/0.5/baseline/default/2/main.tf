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
      Project = "MobilePhotoAppBackend"
    }
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "mobile-photo-app-user-pool"
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "mobile-photo-app-photo-storage"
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

resource "aws_s3_bucket_lifecycle_configuration" "photo_storage_lifecycle" {
  bucket = aws_s3_bucket.photo_storage.id

  rule {
    id     = "AbortIncompleteMultipartUpload"
    status = "Enabled"

    abort_incomplete_multipart_upload {
      days_after_initiation = 7
    }
  }
}

resource "aws_dynamodb_table" "photo_metadata" {
  name         = "mobile-photo-metadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"
  range_key    = "user_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  attribute {
    name = "user_id"
    type = "S"
  }

  attribute {
    name = "likes"
    type = "N"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-app-lambda-exec-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action = "sts:AssumeRole",
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      }
    }]
  })
}

resource "aws_iam_policy" "lambda_policy" {
  name        = "mobile-photo-app-lambda-policy"
  description = "IAM policy for Lambda to access DynamoDB, S3, and Cognito"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ],
        Resource = aws_dynamodb_table.photo_metadata.arn
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = "${aws_s3_bucket.photo_storage.arn}/*"
      },
      {
        Effect = "Allow",
        Action = [
          "cognito-idp:AdminGetUser",
          "cognito-idp:ListUsers"
        ],
        Resource = aws_cognito_user_pool.user_pool.arn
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

# Lambda function source code files and archive build handled by Terraform with archive_file data

data "archive_file" "photo_upload_zip" {
  type        = "zip"
  source_file = "photo_upload.py"
  output_path = "photo_upload.zip"
}

resource "aws_lambda_function" "photo_upload" {
  function_name = "photo-upload"
  handler       = "photo_upload.lambda_handler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn

  filename         = data.archive_file.photo_upload_zip.output_path
  source_code_hash = data.archive_file.photo_upload_zip.output_base64sha256
}

data "archive_file" "photo_browse_zip" {
  type        = "zip"
  source_file = "photo_browse.py"
  output_path = "photo_browse.zip"
}

resource "aws_lambda_function" "photo_browse" {
  function_name = "photo-browse"
  handler       = "photo_browse.lambda_handler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn

  filename         = data.archive_file.photo_browse_zip.output_path
  source_code_hash = data.archive_file.photo_browse_zip.output_base64sha256
}

data "archive_file" "photo_like_zip" {
  type        = "zip"
  source_file = "photo_like.py"
  output_path = "photo_like.zip"
}

resource "aws_lambda_function" "photo_like" {
  function_name = "photo-like"
  handler       = "photo_like.lambda_handler"
  runtime       = "python3.9"
  role          = aws_iam_role.lambda_exec_role.arn

  filename         = data.archive_file.photo_like_zip.output_path
  source_code_hash = data.archive_file.photo_like_zip.output_base64sha256
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name        = "mobile-photo-app-api"
  description = "API Gateway for mobile photo app backend"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_get_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_browse.invoke_arn
}

resource "aws_api_gateway_method" "photos_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_upload.invoke_arn
}

resource "aws_api_gateway_resource" "photos_like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "photos_like_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_like_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos_like.id
  http_method = aws_api_gateway_method.photos_like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_like.invoke_arn
}

resource "aws_lambda_permission" "apigw_photo_upload" {
  statement_id  = "AllowAPIGatewayInvokePhotoUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "apigw_photo_browse" {
  statement_id  = "AllowAPIGatewayInvokePhotoBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "apigw_photo_like" {
  statement_id  = "AllowAPIGatewayInvokePhotoLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.photos_get_lambda,
    aws_api_gateway_integration.photos_post_lambda,
    aws_api_gateway_integration.photos_like_post_lambda
  ]
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
}
