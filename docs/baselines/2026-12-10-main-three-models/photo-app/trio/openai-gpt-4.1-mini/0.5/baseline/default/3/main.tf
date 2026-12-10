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

resource "aws_s3_bucket" "photo_storage" {
  bucket = "photo-sharing-app-photos-unique-123456"

  acl = "private"

  server_side_encryption_configuration {
    rule {
      apply_server_side_encryption_by_default {
        sse_algorithm = "AES256"
      }
    }
  }

  tags = {
    Name = "PhotoStorageBucket"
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

  attribute {
    name = "Likes"
    type = "N"
  }

  tags = {
    Name = "PhotoMetadataTable"
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "photo-sharing-user-pool"

  auto_verified_attributes = ["email"]

  tags = {
    Name = "PhotoSharingUserPool"
  }
}

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name         = "photo-sharing-client"
  user_pool_id = aws_cognito_user_pool.user_pool.id

  explicit_auth_flows = ["ALLOW_USER_PASSWORD_AUTH", "ALLOW_REFRESH_TOKEN_AUTH", "ALLOW_USER_SRP_AUTH"]
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "photo-sharing-lambda-exec-role"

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
  name = "photo-sharing-lambda-policy"
  role = aws_iam_role.lambda_exec_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:ListBucket"
        ]
        Resource = [
          aws_s3_bucket.photo_storage.arn,
          "${aws_s3_bucket.photo_storage.arn}/*"
        ]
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
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

resource "aws_lambda_function" "photo_upload" {
  filename         = "photo_upload.zip"
  function_name    = "photoUploadFunction"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_upload.handler"
  runtime          = "python3.9"
  source_code_hash = filebase64sha256("photo_upload.zip")

  tags = {
    Name = "PhotoUploadLambda"
  }
}

resource "aws_lambda_function" "photo_browse" {
  filename         = "photo_browse.zip"
  function_name    = "photoBrowseFunction"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_browse.handler"
  runtime          = "python3.9"
  source_code_hash = filebase64sha256("photo_browse.zip")

  tags = {
    Name = "PhotoBrowseLambda"
  }
}

resource "aws_lambda_function" "photo_like" {
  filename         = "photo_like.zip"
  function_name    = "photoLikeFunction"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_like.handler"
  runtime          = "python3.9"
  source_code_hash = filebase64sha256("photo_like.zip")

  tags = {
    Name = "PhotoLikeLambda"
  }
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name = "PhotoSharingAPI"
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
  authorization = "COGNITO_USER_POOLS"

  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_method" "photos_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"

  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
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
  authorization = "COGNITO_USER_POOLS"

  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_integration" "photos_get_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.photos_get.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_browse.invoke_arn
}

resource "aws_api_gateway_integration" "photos_post_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.photos_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_upload.invoke_arn
}

resource "aws_api_gateway_integration" "like_post_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.photo_api.id
  resource_id             = aws_api_gateway_resource.like.id
  http_method             = aws_api_gateway_method.like_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_like.invoke_arn
}

resource "aws_lambda_permission" "allow_api_gateway_photo_browse" {
  statement_id  = "AllowAPIGatewayInvokePhotoBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_upload" {
  statement_id  = "AllowAPIGatewayInvokePhotoUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_like" {
  statement_id  = "AllowAPIGatewayInvokePhotoLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_authorizer" "cognito_authorizer" {
  name            = "CognitoAuthorizer"
  rest_api_id     = aws_api_gateway_rest_api.photo_api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

resource "aws_api_gateway_deployment" "photo_api_deployment" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id

  depends_on = [
    aws_api_gateway_integration.photos_get_lambda,
    aws_api_gateway_integration.photos_post_lambda,
    aws_api_gateway_integration.like_post_lambda
  ]
}