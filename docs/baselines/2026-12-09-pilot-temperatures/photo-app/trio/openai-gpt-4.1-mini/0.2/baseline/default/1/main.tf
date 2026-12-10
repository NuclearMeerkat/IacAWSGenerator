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
      Project = "PhotoAppBackend"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "photoapp-photo-storage-bucket"

  acl = "private"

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

  tags = {
    Name = "photo-storage-bucket"
  }
}

resource "aws_s3_bucket_public_access_block" "photo_storage_block" {
  bucket = aws_s3_bucket.photo_storage.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos" {
  name         = "photoapp-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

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

  tags = {
    Name = "photo-metadata-table"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "photoapp-lambda-exec-role"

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
  name = "photoapp-lambda-policy"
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
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.photos.arn
      }
    ]
  })
}

# Lambda function source code files

# upload_handler.py
# Handles photo upload metadata and S3 upload presigned URL generation

# browse_handler.py
# Handles browsing photos metadata

# like_handler.py
# Handles liking a photo (incrementing likes count)

# We create archive_file data sources for each lambda

data "archive_file" "upload_lambda_zip" {
  type        = "zip"
  source_file = "upload_handler.py"
  output_path = "upload_handler.zip"
}

data "archive_file" "browse_lambda_zip" {
  type        = "zip"
  source_file = "browse_handler.py"
  output_path = "browse_handler.zip"
}

data "archive_file" "like_lambda_zip" {
  type        = "zip"
  source_file = "like_handler.py"
  output_path = "like_handler.zip"
}

resource "aws_lambda_function" "upload_lambda" {
  function_name = "photoapp-upload-lambda"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "upload_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_lambda_zip.output_path
  source_code_hash = data.archive_file.upload_lambda_zip.output_base64sha256

  tags = {
    Name = "upload-lambda"
  }
}

resource "aws_lambda_function" "browse_lambda" {
  function_name = "photoapp-browse-lambda"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "browse_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_lambda_zip.output_path
  source_code_hash = data.archive_file.browse_lambda_zip.output_base64sha256

  tags = {
    Name = "browse-lambda"
  }
}

resource "aws_lambda_function" "like_lambda" {
  function_name = "photoapp-like-lambda"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "like_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.like_lambda_zip.output_path
  source_code_hash = data.archive_file.like_lambda_zip.output_base64sha256

  tags = {
    Name = "like-lambda"
  }
}

resource "aws_apigatewayv2_api" "photoapp_api" {
  name          = "photoapp-api"
  protocol_type = "HTTP"

  tags = {
    Name = "photoapp-api"
  }
}

resource "aws_apigatewayv2_integration" "upload_integration" {
  api_id                 = aws_apigatewayv2_api.photoapp_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.upload_lambda.invoke_arn
  integration_method     = "POST"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_integration" "browse_integration" {
  api_id                 = aws_apigatewayv2_api.photoapp_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.browse_lambda.invoke_arn
  integration_method     = "GET"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_integration" "like_integration" {
  api_id                 = aws_apigatewayv2_api.photoapp_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.like_lambda.invoke_arn
  integration_method     = "POST"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "upload_route" {
  api_id    = aws_apigatewayv2_api.photoapp_api.id
  route_key = "POST /upload"
  target    = "integrations/${aws_apigatewayv2_integration.upload_integration.id}"
}

resource "aws_apigatewayv2_route" "browse_route" {
  api_id    = aws_apigatewayv2_api.photoapp_api.id
  route_key = "GET /browse"
  target    = "integrations/${aws_apigatewayv2_integration.browse_integration.id}"
}

resource "aws_apigatewayv2_route" "like_route" {
  api_id    = aws_apigatewayv2_api.photoapp_api.id
  route_key = "POST /like"
  target    = "integrations/${aws_apigatewayv2_integration.like_integration.id}"
}

resource "aws_lambda_permission" "upload_lambda_apigw" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.photoapp_api.execution_arn}/*/POST/upload"
}

resource "aws_lambda_permission" "browse_lambda_apigw" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.photoapp_api.execution_arn}/*/GET/browse"
}

resource "aws_lambda_permission" "like_lambda_apigw" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.photoapp_api.execution_arn}/*/POST/like"
}
