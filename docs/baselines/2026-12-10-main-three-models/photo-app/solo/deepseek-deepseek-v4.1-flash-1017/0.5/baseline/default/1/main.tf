terraform {
  required_version = ">= 1.5.0"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.4.0"
    }
  }
}

provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project = var.project
    }
  }
}

data "aws_caller_identity" "current" {}

# ---------------------------------------------------------------------------
# Photo storage
# ---------------------------------------------------------------------------

resource "aws_s3_bucket" "photos" {
  bucket = "${var.project}-photos-${data.aws_caller_identity.current.account_id}"
}

resource "aws_s3_bucket_public_access_block" "photos" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photos" {
  bucket = aws_s3_bucket.photos.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

# ---------------------------------------------------------------------------
# Metadata tables
# ---------------------------------------------------------------------------

resource "aws_dynamodb_table" "photos" {
  name         = "${var.project}-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }
}

resource "aws_dynamodb_table" "likes" {
  name         = "${var.project}-likes"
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
}

# ---------------------------------------------------------------------------
# User identity
# ---------------------------------------------------------------------------

resource "aws_cognito_user_pool" "users" {
  name                     = "${var.project}-users"
  username_attributes      = ["email"]
  auto_verified_attributes = ["email"]

  password_policy {
    minimum_length    = 12
    require_lowercase = true
    require_uppercase = true
    require_numbers   = true
    require_symbols   = false
  }
}

resource "aws_cognito_user_pool_client" "mobile" {
  name                          = "${var.project}-mobile"
  user_pool_id                  = aws_cognito_user_pool.users.id
  generate_secret               = false
  explicit_auth_flows           = ["ALLOW_USER_SRP_AUTH", "ALLOW_REFRESH_TOKEN_AUTH"]
  prevent_user_existence_errors = "ENABLED"
}

# ---------------------------------------------------------------------------
# Lambda packaging
# ---------------------------------------------------------------------------

data "archive_file" "upload" {
  type        = "zip"
  source_file = "${path.module}/lambda/upload.py"
  output_path = "${path.module}/build/upload.zip"
}

data "archive_file" "list_photos" {
  type        = "zip"
  source_file = "${path.module}/lambda/list_photos.py"
  output_path = "${path.module}/build/list_photos.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/lambda/like.py"
  output_path = "${path.module}/build/like.zip"
}

# ---------------------------------------------------------------------------
# IAM
# ---------------------------------------------------------------------------

data "aws_iam_policy_document" "lambda_assume" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "upload" {
  name               = "${var.project}-upload"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy_attachment" "upload_logs" {
  role       = aws_iam_role.upload.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "upload" {
  statement {
    effect    = "Allow"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]
  }

  statement {
    effect    = "Allow"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "upload" {
  name   = "${var.project}-upload"
  role   = aws_iam_role.upload.id
  policy = data.aws_iam_policy_document.upload.json
}

resource "aws_iam_role" "list_photos" {
  name               = "${var.project}-list-photos"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy_attachment" "list_photos_logs" {
  role       = aws_iam_role.list_photos.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "list_photos" {
  statement {
    effect    = "Allow"
    actions   = ["s3:GetObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]
  }

  statement {
    effect    = "Allow"
    actions   = ["dynamodb:Scan"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "list_photos" {
  name   = "${var.project}-list-photos"
  role   = aws_iam_role.list_photos.id
  policy = data.aws_iam_policy_document.list_photos.json
}

resource "aws_iam_role" "like" {
  name               = "${var.project}-like"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
}

resource "aws_iam_role_policy_attachment" "like_logs" {
  role       = aws_iam_role.like.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "like" {
  statement {
    effect    = "Allow"
    actions   = ["dynamodb:PutItem", "dynamodb:DeleteItem"]
    resources = [aws_dynamodb_table.likes.arn]
  }

  statement {
    effect    = "Allow"
    actions   = ["dynamodb:UpdateItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "like" {
  name   = "${var.project}-like"
  role   = aws_iam_role.like.id
  policy = data.aws_iam_policy_document.like.json
}

# ---------------------------------------------------------------------------
# Lambda functions
# ---------------------------------------------------------------------------

resource "aws_lambda_function" "upload" {
  function_name    = "${var.project}-upload"
  role             = aws_iam_role.upload.arn
  handler          = "upload.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      PHOTOS_BUCKET = aws_s3_bucket.photos.id
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
    }
  }
}

resource "aws_lambda_function" "list_photos" {
  function_name    = "${var.project}-list-photos"
  role             = aws_iam_role.list_photos.arn
  handler          = "list_photos.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list_photos.output_path
  source_code_hash = data.archive_file.list_photos.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      PHOTOS_BUCKET = aws_s3_bucket.photos.id
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
    }
  }
}

resource "aws_lambda_function" "like" {
  function_name    = "${var.project}-like"
  role             = aws_iam_role.like.arn
  handler          = "like.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      LIKES_TABLE  = aws_dynamodb_table.likes.name
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
    }
  }
}

# ---------------------------------------------------------------------------
# API Gateway
# ---------------------------------------------------------------------------

resource "aws_apigatewayv2_api" "api" {
  name          = "${var.project}-api"
  protocol_type = "HTTP"

  cors_configuration {
    allow_origins = ["*"]
    allow_methods = ["GET", "POST", "OPTIONS"]
    allow_headers = ["Authorization", "Content-Type"]
  }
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

resource "aws_apigatewayv2_integration" "list_photos" {
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.list_photos.invoke_arn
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

resource "aws_apigatewayv2_route" "list_photos" {
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = "GET /photos"
  target             = "integrations/${aws_apigatewayv2_integration.list_photos.id}"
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

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
}

resource "aws_lambda_permission" "upload" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "list_photos" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.list_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

# ---------------------------------------------------------------------------
# Outputs
# ---------------------------------------------------------------------------

output "api_endpoint" {
  value = aws_apigatewayv2_stage.default.invoke_url
}

output "photos_bucket" {
  value = aws_s3_bucket.photos.id
}

output "user_pool_id" {
  value = aws_cognito_user_pool.users.id
}

output "user_pool_client_id" {
  value = aws_cognito_user_pool_client.mobile.id
}
