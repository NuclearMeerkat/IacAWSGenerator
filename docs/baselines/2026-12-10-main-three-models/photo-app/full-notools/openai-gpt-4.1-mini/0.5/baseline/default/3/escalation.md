# Escalation

Outcome: GateFailed

## Remaining issues
- checkov main.tf:47 [UNKNOWN] CKV_AWS_70: Ensure S3 bucket does not allow an action with any Principal
Advisory findings: 33.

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

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name                = "photo-sharing-client"
  user_pool_id        = aws_cognito_user_pool.user_pool.id
  explicit_auth_flows = ["ALLOW_USER_PASSWORD_AUTH", "ALLOW_REFRESH_TOKEN_AUTH", "ALLOW_USER_SRP_AUTH"]
}

resource "aws_s3_bucket" "photo_bucket" {
  bucket = "photo-sharing-app-photos-123456789"

  tags = {
    Name = "photo-storage"
  }
}

resource "aws_s3_bucket_public_access_block" "photo_bucket_public_access" {
  bucket                  = aws_s3_bucket.photo_bucket.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_policy" "photo_bucket_policy" {
  bucket = aws_s3_bucket.photo_bucket.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid       = "PublicReadGetObject"
        Effect    = "Allow"
        Principal = { "AWS" = "*" }
        Action    = ["s3:GetObject"]
        Resource  = "${aws_s3_bucket.photo_bucket.arn}/*"
      }
    ]
  })
}

resource "aws_dynamodb_table" "photos_metadata" {
  name         = "photo-metadata"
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

  tags = {
    Name = "photo-metadata"
  }
}

# IAM Role for Lambda functions
resource "aws_iam_role" "lambda_exec_role" {
  name = "photo-sharing-lambda-exec-role"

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
  name = "photo-sharing-lambda-policy"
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
          "s3:GetObject"
        ]
        Resource = "${aws_s3_bucket.photo_bucket.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Scan"
        ]
        Resource = aws_dynamodb_table.photos_metadata.arn
      }
    ]
  })
}

# Lambda function: upload
data "archive_file" "upload_lambda_zip" {
  type        = "zip"
  source_file = "upload_handler.py"
  output_path = "upload_handler.zip"
}

resource "aws_lambda_function" "upload" {
  function_name = "upload-photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "upload_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_lambda_zip.output_path
  source_code_hash = data.archive_file.upload_lambda_zip.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_bucket.bucket
      DDB_TABLE    = aws_dynamodb_table.photos_metadata.name
    }
  }
}

# Lambda function: browse
data "archive_file" "browse_lambda_zip" {
  type        = "zip"
  source_file = "browse_handler.py"
  output_path = "browse_handler.zip"
}

resource "aws_lambda_function" "browse" {
  function_name = "browse-photos"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "browse_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_lambda_zip.output_path
  source_code_hash = data.archive_file.browse_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }
}

# Lambda function: like
data "archive_file" "like_lambda_zip" {
  type        = "zip"
  source_file = "like_handler.py"
  output_path = "like_handler.zip"
}

resource "aws_lambda_function" "like" {
  function_name = "like-photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "like_handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.like_lambda_zip.output_path
  source_code_hash = data.archive_file.like_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }
}

resource "aws_api_gateway_rest_api" "api" {
  name = "photo-sharing-api"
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

resource "aws_api_gateway_method" "upload_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_method" "browse_get" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_method" "like_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photo_id.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "upload_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.upload_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload.invoke_arn
}

resource "aws_api_gateway_integration" "browse_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.browse_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse.invoke_arn
}

resource "aws_api_gateway_integration" "like_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photo_id.id
  http_method = aws_api_gateway_method.like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like.invoke_arn
}

resource "aws_lambda_permission" "apigw_upload" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "apigw_browse" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "apigw_like" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos/*"
}

resource "aws_api_gateway_authorizer" "cognito" {
  name            = "cognito-authorizer"
  rest_api_id     = aws_api_gateway_rest_api.api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

resource "aws_api_gateway_deployment" "deployment" {
  depends_on = [
    aws_api_gateway_integration.upload_integration,
    aws_api_gateway_integration.browse_integration,
    aws_api_gateway_integration.like_integration
  ]
  rest_api_id = aws_api_gateway_rest_api.api.id

  lifecycle {
    create_before_destroy = true
  }
}

