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
      Project = "mobile-photo-app"
    }
  }
}

resource "aws_s3_bucket" "photos" {
  bucket = "mobile-photo-app-photos-${random_id.bucket_id.hex}"

  acl = "private"

  force_destroy = false

  versioning {
    enabled = true
  }

  server_side_encryption_configuration {
    rule {
      apply_server_side_encryption_by_default {
        sse_algorithm = "AES256"
      }
    }
  }
}

resource "aws_s3_bucket_public_access_block" "photos_block" {
  bucket = aws_s3_bucket.photos.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "random_id" "bucket_id" {
  byte_length = 4
}

resource "aws_dynamodb_table" "photos" {
  name         = "mobile-photo-app-photos"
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

  attribute {
    name = "Likes"
    type = "N"
  }

  tags = {
    Name = "mobile-photo-app-photos"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-app-lambda-exec-role"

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
  name = "mobile-photo-app-lambda-policy"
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
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject"
        ]
        Resource = "${aws_s3_bucket.photos.arn}/*"
      }
    ]
  })
}

resource "aws_lambda_function" "upload_photo" {
  function_name = "upload_photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.upload_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_photo.output_path
  source_code_hash = data.archive_file.upload_photo.output_base64sha256

  environment {
    variables = {
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
      PHOTOS_BUCKET = aws_s3_bucket.photos.bucket
    }
  }
}

data "archive_file" "upload_photo" {
  type        = "zip"
  source_file = "upload_handler.py"
  output_path = "upload_handler.zip"
}

resource "aws_lambda_function" "browse_photos" {
  function_name = "browse_photos"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.browse_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_photos.output_path
  source_code_hash = data.archive_file.browse_photos.output_base64sha256

  environment {
    variables = {
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
      PHOTOS_BUCKET = aws_s3_bucket.photos.bucket
    }
  }
}

data "archive_file" "browse_photos" {
  type        = "zip"
  source_file = "browse_handler.py"
  output_path = "browse_handler.zip"
}

resource "aws_apigatewayv2_api" "http_api" {
  name          = "mobile-photo-app-api"
  protocol_type = "HTTP"
}

resource "aws_apigatewayv2_integration" "upload_integration" {
  api_id                 = aws_apigatewayv2_api.http_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.upload_photo.invoke_arn
  integration_method     = "POST"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_integration" "browse_integration" {
  api_id                 = aws_apigatewayv2_api.http_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.browse_photos.invoke_arn
  integration_method     = "GET"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "upload_route" {
  api_id    = aws_apigatewayv2_api.http_api.id
  route_key = "POST /upload"
  target    = "integrations/${aws_apigatewayv2_integration.upload_integration.id}"
}

resource "aws_apigatewayv2_route" "browse_route" {
  api_id    = aws_apigatewayv2_api.http_api.id
  route_key = "GET /browse"
  target    = "integrations/${aws_apigatewayv2_integration.browse_integration.id}"
}

resource "aws_lambda_permission" "allow_apigw_upload" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.http_api.execution_arn}/*/POST/upload"
}

resource "aws_lambda_permission" "allow_apigw_browse" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.http_api.execution_arn}/*/GET/browse"
}
