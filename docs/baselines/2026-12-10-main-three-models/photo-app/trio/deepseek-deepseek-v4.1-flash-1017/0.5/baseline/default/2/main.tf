terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.0.0"
    }
  }
}

provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "photo-sharing"
    }
  }
}

data "aws_caller_identity" "current" {}

# ---------------------------------------------------------------------------
# S3 photo bucket
# ---------------------------------------------------------------------------
resource "aws_s3_bucket" "photos" {
  bucket = "photo-sharing-uploads-${data.aws_caller_identity.current.account_id}"
}

resource "aws_s3_bucket_versioning" "photos" {
  bucket = aws_s3_bucket.photos.id
  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_public_access_block" "photos" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_cors_configuration" "photos" {
  bucket = aws_s3_bucket.photos.id

  cors_rule {
    allowed_headers = ["*"]
    allowed_methods = ["PUT", "GET"]
    allowed_origins = ["*"]
    expose_headers  = ["ETag"]
    max_age_seconds = 3000
  }
}

# ---------------------------------------------------------------------------
# CloudFront distribution with origin access control
# ---------------------------------------------------------------------------
resource "aws_cloudfront_origin_access_control" "photos" {
  name                              = "photo-sharing-oac"
  origin_access_control_origin_type = "s3"
  signing_behavior                  = "always"
  signing_protocol                  = "sigv4"
}

resource "aws_cloudfront_distribution" "photos" {
  enabled = true

  origin {
    domain_name              = aws_s3_bucket.photos.bucket_regional_domain_name
    origin_id                = "s3-photos"
    origin_access_control_id = aws_cloudfront_origin_access_control.photos.id
  }

  default_cache_behavior {
    allowed_methods        = ["GET", "HEAD"]
    cached_methods         = ["GET", "HEAD"]
    target_origin_id       = "s3-photos"
    viewer_protocol_policy = "redirect-to-https"

    forwarded_values {
      query_string = false
      cookies {
        forward = "none"
      }
    }
  }

  restrictions {
    geo_restriction {
      restriction_type = "none"
    }
  }

  viewer_certificate {
    cloudfront_default_certificate = true
  }
}

data "aws_iam_policy_document" "photos_bucket" {
  statement {
    sid       = "AllowCloudFrontOAC"
    actions   = ["s3:GetObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]

    principals {
      type        = "Service"
      identifiers = ["cloudfront.amazonaws.com"]
    }

    condition {
      test     = "StringEquals"
      variable = "AWS:SourceArn"
      values   = [aws_cloudfront_distribution.photos.arn]
    }
  }
}

resource "aws_s3_bucket_policy" "photos" {
  bucket = aws_s3_bucket.photos.id
  policy = data.aws_iam_policy_document.photos_bucket.json
}

# ---------------------------------------------------------------------------
# Cognito user pool and mobile app client
# ---------------------------------------------------------------------------
resource "aws_cognito_user_pool" "users" {
  name = "photo-sharing-users"

  password_policy {
    minimum_length = 8
  }
}

resource "aws_cognito_user_pool_client" "mobile" {
  name                = "photo-sharing-mobile"
  user_pool_id        = aws_cognito_user_pool.users.id
  generate_secret     = false
  explicit_auth_flows = ["ALLOW_USER_SRP_AUTH", "ALLOW_REFRESH_TOKEN_AUTH"]
}

# ---------------------------------------------------------------------------
# DynamoDB tables
# ---------------------------------------------------------------------------
resource "aws_dynamodb_table" "photos" {
  name         = "photo-sharing-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"

  attribute {
    name = "photoId"
    type = "S"
  }

  attribute {
    name = "ownerId"
    type = "S"
  }

  global_secondary_index {
    name            = "ownerId-index"
    hash_key        = "ownerId"
    projection_type = "ALL"
  }
}

resource "aws_dynamodb_table" "likes" {
  name         = "photo-sharing-likes"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"
  range_key    = "userId"

  attribute {
    name = "photoId"
    type = "S"
  }

  attribute {
    name = "userId"
    type = "S"
  }
}

# ---------------------------------------------------------------------------
# CloudWatch log groups
# ---------------------------------------------------------------------------
resource "aws_cloudwatch_log_group" "upload" {
  name              = "/aws/lambda/photo-upload"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "list" {
  name              = "/aws/lambda/photo-list"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "like" {
  name              = "/aws/lambda/photo-like"
  retention_in_days = 14
}

# ---------------------------------------------------------------------------
# IAM roles and policies
# ---------------------------------------------------------------------------
data "aws_iam_policy_document" "lambda_assume" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "upload" {
  name               = "photo-upload-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy" "upload" {
  name = "photo-upload-policy"
  role = aws_iam_role.upload.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.photos.arn}/photos/*"
      },
      {
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.upload.arn}:*"
      }
    ]
  })
}

resource "aws_iam_role" "list" {
  name               = "photo-list-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy" "list" {
  name = "photo-list-policy"
  role = aws_iam_role.list.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["dynamodb:Scan", "dynamodb:GetItem"]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.list.arn}:*"
      }
    ]
  })
}

resource "aws_iam_role" "like" {
  name               = "photo-like-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy" "like" {
  name = "photo-like-policy"
  role = aws_iam_role.like.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem", "dynamodb:DeleteItem"]
        Resource = aws_dynamodb_table.likes.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.like.arn}:*"
      }
    ]
  })
}

# ---------------------------------------------------------------------------
# Lambda deployment packages
# ---------------------------------------------------------------------------
data "archive_file" "upload" {
  type        = "zip"
  source_file = "${path.module}/handler_upload.py"
  output_path = "${path.module}/build/upload.zip"
}

data "archive_file" "list" {
  type        = "zip"
  source_file = "${path.module}/handler_list.py"
  output_path = "${path.module}/build/list.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/handler_like.py"
  output_path = "${path.module}/build/like.zip"
}

# ---------------------------------------------------------------------------
# Lambda functions
# ---------------------------------------------------------------------------
resource "aws_lambda_function" "upload" {
  function_name    = "photo-upload"
  role             = aws_iam_role.upload.arn
  handler          = "handler_upload.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256

  environment {
    variables = {
      PHOTO_TABLE  = aws_dynamodb_table.photos.name
      PHOTO_BUCKET = aws_s3_bucket.photos.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.upload]
}

resource "aws_lambda_function" "list" {
  function_name    = "photo-list"
  role             = aws_iam_role.list.arn
  handler          = "handler_list.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list.output_path
  source_code_hash = data.archive_file.list.output_base64sha256

  environment {
    variables = {
      PHOTO_TABLE       = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.list]
}

resource "aws_lambda_function" "like" {
  function_name    = "photo-like"
  role             = aws_iam_role.like.arn
  handler          = "handler_like.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256

  environment {
    variables = {
      LIKE_TABLE = aws_dynamodb_table.likes.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like]
}

# ---------------------------------------------------------------------------
# API Gateway HTTP API
# ---------------------------------------------------------------------------
resource "aws_apigatewayv2_api" "api" {
  name          = "photo-sharing-api"
  protocol_type = "HTTP"
}

resource "aws_apigatewayv2_authorizer" "cognito" {
  api_id           = aws_apigatewayv2_api.api.id
  authorizer_type  = "JWT"
  identity_sources = ["$request.header.Authorization"]
  name             = "cognito"

  jwt_configuration {
    audience = [aws_cognito_user_pool_client.mobile.id]
    issuer   = "https://${aws_cognito_user_pool.users.endpoint}"
  }
}

resource "aws_apigatewayv2_integration" "upload" {
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.upload.invoke_arn
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_integration" "list" {
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.list.invoke_arn
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_integration" "like" {
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.like.invoke_arn
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "upload" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "POST /photos"
  target             = "integrations/${aws_apigatewayv2_integration.upload.id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_route" "list" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "GET /photos"
  target             = "integrations/${aws_apigatewayv2_integration.list.id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_route" "get" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "GET /photos/{photoId}"
  target             = "integrations/${aws_apigatewayv2_integration.list.id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_route" "like" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "POST /photos/{photoId}/like"
  target             = "integrations/${aws_apigatewayv2_integration.like.id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_route" "unlike" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "DELETE /photos/{photoId}/like"
  target             = "integrations/${aws_apigatewayv2_integration.like.id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
}

# ---------------------------------------------------------------------------
# Lambda invoke permissions for API Gateway
# ---------------------------------------------------------------------------
resource "aws_lambda_permission" "upload" {
  statement_id  = "AllowAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "list" {
  statement_id  = "AllowAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.list.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like" {
  statement_id  = "AllowAPIGateway"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}
