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
      Project = "photo-sharing-backend"
    }
  }
}

resource "aws_s3_bucket" "photo_bucket" {
  bucket = "photo-sharing-app-uploads-unique-12345"

  tags = {
    Name = "photo-sharing-photo-bucket"
  }
}

resource "aws_s3_bucket_public_access_block" "photo_bucket_block" {
  bucket = aws_s3_bucket.photo_bucket.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos" {
  name         = "PhotoMetadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoID"

  attribute {
    name = "PhotoID"
    type = "S"
  }

  attribute {
    name = "UserID"
    type = "S"
  }

  tags = {
    Name = "photo-metadata-table"
  }
}

# IAM Role and Policies for Lambda Functions
resource "aws_iam_role" "lambda_exec_role" {
  name = "PhotoAppLambdaRole"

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

resource "aws_iam_policy" "lambda_policy" {
  name = "PhotoAppLambdaPolicy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject"
        ],
        Resource = ["${aws_s3_bucket.photo_bucket.arn}/*"]
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:GetItem",
          "dynamodb:Query"
        ],
        Resource = [aws_dynamodb_table.photos.arn]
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

# Lambda Functions

# 1. Upload photo function
resource "aws_lambda_function" "upload_photo" {
  filename         = data.archive_file.upload_photo_zip.output_path
  function_name    = "upload_photo_function"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "upload_photo.handler"
  source_code_hash = data.archive_file.upload_photo_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

data "archive_file" "upload_photo_zip" {
  type        = "zip"
  source_file = "upload_photo.py"
  output_path = "upload_photo.zip"
}

# 2. Get gallery function
resource "aws_lambda_function" "get_gallery" {
  filename         = data.archive_file.get_gallery_zip.output_path
  function_name    = "get_gallery_function"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "get_gallery.handler"
  source_code_hash = data.archive_file.get_gallery_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

data "archive_file" "get_gallery_zip" {
  type        = "zip"
  source_file = "get_gallery.py"
  output_path = "get_gallery.zip"
}

# 3. Like photo function
resource "aws_lambda_function" "like_photo" {
  filename         = data.archive_file.like_photo_zip.output_path
  function_name    = "like_photo_function"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "like_photo.handler"
  source_code_hash = data.archive_file.like_photo_zip.output_base64sha256
  runtime          = "python3.9"
  publish          = true
}

data "archive_file" "like_photo_zip" {
  type        = "zip"
  source_file = "like_photo.py"
  output_path = "like_photo.zip"
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "photo_api" {
  name = "photo-sharing-api"
}

# Resource for /photos
resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

# POST /photos - upload photo
resource "aws_api_gateway_method" "post_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_photos_integration" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.post_photos.http_method
  type                    = "AWS_PROXY"
  integration_http_method = "POST"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

# GET /photos - get gallery
resource "aws_api_gateway_method" "get_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_photos_integration" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.get_photos.http_method
  type                    = "AWS_PROXY"
  integration_http_method = "POST"
  uri                     = aws_lambda_function.get_gallery.invoke_arn
}

# Resource /photos/like
resource "aws_api_gateway_resource" "photos_like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

# POST /photos/like - like photo
resource "aws_api_gateway_method" "post_photos_like" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_photos_like_integration" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.photos_like.id
  http_method             = aws_api_gateway_method.post_photos_like.http_method
  type                    = "AWS_PROXY"
  integration_http_method = "POST"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

# Deploy API
resource "aws_api_gateway_deployment" "photo_api_deployment" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id

  depends_on = [
    aws_api_gateway_integration.post_photos_integration,
    aws_api_gateway_integration.get_photos_integration,
    aws_api_gateway_integration.post_photos_like_integration
  ]
}

# Lambda permissions for API Gateway to invoke
resource "aws_lambda_permission" "apigw_invoke_upload_photo" {
  statement_id  = "AllowAPIGatewayInvokeUploadPhoto"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "apigw_invoke_get_gallery" {
  statement_id  = "AllowAPIGatewayInvokeGetGallery"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_gallery.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "apigw_invoke_like_photo" {
  statement_id  = "AllowAPIGatewayInvokeLikePhoto"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}
