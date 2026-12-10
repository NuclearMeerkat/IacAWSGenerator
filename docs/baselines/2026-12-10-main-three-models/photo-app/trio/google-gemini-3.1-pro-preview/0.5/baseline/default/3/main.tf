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

resource "aws_s3_bucket" "photos" {
  bucket_prefix = "photo-storage-"
}

resource "aws_s3_bucket_public_access_block" "photos" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "metadata" {
  name         = "PhotoMetadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoId"

  attribute {
    name = "PhotoId"
    type = "S"
  }
}

resource "aws_iam_role" "lambda_role" {
  name = "photo_app_lambda_role"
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
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "photo_app_lambda_policy"
  role = aws_iam_role.lambda_role.id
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
          "s3:GetObject"
        ]
        Resource = "${aws_s3_bucket.photos.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Scan",
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.metadata.arn
      }
    ]
  })
}

data "archive_file" "upload_zip" {
  type        = "zip"
  source_file = "upload.py"
  output_path = "upload.zip"
}

data "archive_file" "browse_zip" {
  type        = "zip"
  source_file = "browse.py"
  output_path = "browse.zip"
}

data "archive_file" "like_zip" {
  type        = "zip"
  source_file = "like.py"
  output_path = "like.zip"
}

resource "aws_lambda_function" "upload" {
  function_name    = "UploadPhoto"
  role             = aws_iam_role.lambda_role.arn
  handler          = "upload.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.upload_zip.output_path
  source_code_hash = data.archive_file.upload_zip.output_base64sha256
  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photos.bucket
      TABLE_NAME  = aws_dynamodb_table.metadata.name
    }
  }
}

resource "aws_lambda_function" "browse" {
  function_name    = "BrowsePhotos"
  role             = aws_iam_role.lambda_role.arn
  handler          = "browse.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.browse_zip.output_path
  source_code_hash = data.archive_file.browse_zip.output_base64sha256
  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photos.bucket
      TABLE_NAME  = aws_dynamodb_table.metadata.name
    }
  }
}

resource "aws_lambda_function" "like" {
  function_name    = "LikePhoto"
  role             = aws_iam_role.lambda_role.arn
  handler          = "like.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.like_zip.output_path
  source_code_hash = data.archive_file.like_zip.output_base64sha256
  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.metadata.name
    }
  }
}

resource "aws_apigatewayv2_api" "api" {
  name          = "PhotoAppAPI"
  protocol_type = "HTTP"
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
}

resource "aws_apigatewayv2_integration" "upload" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.upload.invoke_arn
}

resource "aws_apigatewayv2_route" "upload" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "POST /upload"
  target    = "integrations/${aws_apigatewayv2_integration.upload.id}"
}

resource "aws_lambda_permission" "upload_api" {
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_apigatewayv2_integration" "browse" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.browse.invoke_arn
}

resource "aws_apigatewayv2_route" "browse" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "GET /browse"
  target    = "integrations/${aws_apigatewayv2_integration.browse.id}"
}

resource "aws_lambda_permission" "browse_api" {
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_apigatewayv2_integration" "like" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.like.invoke_arn
}

resource "aws_apigatewayv2_route" "like" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "POST /like"
  target    = "integrations/${aws_apigatewayv2_integration.like.id}"
}

resource "aws_lambda_permission" "like_api" {
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}
