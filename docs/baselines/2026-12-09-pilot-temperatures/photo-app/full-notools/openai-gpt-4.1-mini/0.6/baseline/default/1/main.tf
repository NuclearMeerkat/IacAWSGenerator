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
      Project = "mobile-photo-sharing"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "mobile-photo-sharing-app-photos"

  tags = {
    Name = "photo-storage"
  }
}

resource "aws_s3_bucket_acl" "photo_storage_acl" {
  bucket = aws_s3_bucket.photo_storage.id
  acl    = "private"
}

resource "aws_s3_bucket_public_access_block" "photo_storage_block" {
  bucket = aws_s3_bucket.photo_storage.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos" {
  name         = "mobile-photo-sharing-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  tags = {
    Name = "photos-table"
  }
}

# IAM role for Lambda functions
resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-sharing-lambda-exec"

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
  name = "mobile-photo-sharing-lambda-policy"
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
        Resource = "${aws_s3_bucket.photo_storage.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query",
          "dynamodb:Scan"
        ]
        Resource = aws_dynamodb_table.photos.arn
      }
    ]
  })
}

# Lambda function: upload photo
data "archive_file" "upload_photo_lambda_zip" {
  type        = "zip"
  source_file = "upload_photo_handler.py"
  output_path = "upload_photo_handler.zip"
}

resource "aws_lambda_function" "upload_photo" {
  filename         = data.archive_file.upload_photo_lambda_zip.output_path
  function_name    = "upload_photo"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "upload_photo_handler.lambda_handler"
  source_code_hash = data.archive_file.upload_photo_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

# Lambda function: list photos
data "archive_file" "list_photos_lambda_zip" {
  type        = "zip"
  source_file = "list_photos_handler.py"
  output_path = "list_photos_handler.zip"
}

resource "aws_lambda_function" "list_photos" {
  filename         = data.archive_file.list_photos_lambda_zip.output_path
  function_name    = "list_photos"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "list_photos_handler.lambda_handler"
  source_code_hash = data.archive_file.list_photos_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

# Lambda function: like photo
data "archive_file" "like_photo_lambda_zip" {
  type        = "zip"
  source_file = "like_photo_handler.py"
  output_path = "like_photo_handler.zip"
}

resource "aws_lambda_function" "like_photo" {
  filename         = data.archive_file.like_photo_lambda_zip.output_path
  function_name    = "like_photo"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "like_photo_handler.lambda_handler"
  source_code_hash = data.archive_file.like_photo_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name = "mobile-photo-sharing-api"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "upload_photo_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "upload_photo_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.upload_photo_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_method" "list_photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "list_photos_get_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.list_photos_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.list_photos.invoke_arn
}

resource "aws_api_gateway_resource" "photo_like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "like_photo_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photo_like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "like_photo_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photo_like.id
  http_method = aws_api_gateway_method.like_photo_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

resource "aws_lambda_permission" "allow_api_gateway_upload_photo" {
  statement_id  = "AllowAPIGatewayInvokeUploadPhoto"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_list_photos" {
  statement_id  = "AllowAPIGatewayInvokeListPhotos"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.list_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_like_photo" {
  statement_id  = "AllowAPIGatewayInvokeLikePhoto"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_deployment" "deployment" {
  depends_on = [
    aws_api_gateway_integration.upload_photo_post_lambda,
    aws_api_gateway_integration.list_photos_get_lambda,
    aws_api_gateway_integration.like_photo_post_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_api.id
}
