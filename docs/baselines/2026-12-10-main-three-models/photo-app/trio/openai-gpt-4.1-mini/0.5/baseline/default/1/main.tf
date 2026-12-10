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

resource "aws_cognito_user_pool" "user_pool" {
  name = "mobile-photo-app-user-pool"

  username_attributes = ["email"]

  auto_verified_attributes = ["email"]

  password_policy {
    minimum_length    = 8
    require_lowercase = true
    require_numbers   = true
    require_symbols   = false
    require_uppercase = true
  }

  tags = {
    Name = "mobile-photo-app-user-pool"
  }
}

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name         = "mobile-photo-app-client"
  user_pool_id = aws_cognito_user_pool.user_pool.id

  explicit_auth_flows = ["ALLOW_USER_PASSWORD_AUTH", "ALLOW_REFRESH_TOKEN_AUTH", "ALLOW_USER_SRP_AUTH"]

  generate_secret = false

  tags = {
    Name = "mobile-photo-app-client"
  }
}

resource "aws_s3_bucket" "photos_bucket" {
  bucket = "mobile-photo-app-photos-bucket-${random_id.bucket_id.hex}"

  acl = "private"

  tags = {
    Name = "mobile-photo-app-photos-bucket"
  }
}

resource "aws_s3_bucket_public_access_block" "photos_bucket_public_access" {
  bucket = aws_s3_bucket.photos_bucket.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "random_id" "bucket_id" {
  byte_length = 4
}

resource "aws_dynamodb_table" "photos_metadata" {
  name         = "mobile-photo-app-photos-metadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"

  attribute {
    name = "photoId"
    type = "S"
  }

  attribute {
    name = "userId"
    type = "S"
  }

  attribute {
    name = "createdAt"
    type = "S"
  }

  global_secondary_index {
    name            = "UserIndex"
    hash_key        = "userId"
    projection_type = "ALL"
  }

  tags = {
    Name = "mobile-photo-app-photos-metadata"
  }
}

resource "aws_dynamodb_table" "photo_likes" {
  name         = "mobile-photo-app-photo-likes"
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

  tags = {
    Name = "mobile-photo-app-photo-likes"
  }
}

# Lambda execution role
resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-app-lambda-exec-role"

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

  tags = {
    Name = "mobile-photo-app-lambda-exec-role"
  }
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
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/mobile-photo-app-*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:Query",
          "dynamodb:UpdateItem",
          "dynamodb:DeleteItem"
        ]
        Resource = [
          aws_dynamodb_table.photos_metadata.arn,
          aws_dynamodb_table.photo_likes.arn
        ]
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.photos_bucket.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "cognito-idp:AdminGetUser"
        ]
        Resource = aws_cognito_user_pool.user_pool.arn
      }
    ]
  })
}

# Lambda function for photo upload handler
resource "aws_lambda_function" "photo_upload" {
  filename         = data.archive_file.photo_upload_zip.output_path
  function_name    = "mobile-photo-app-photo-upload"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_upload.handler"
  runtime          = "python3.9"
  source_code_hash = data.archive_file.photo_upload_zip.output_base64sha256

  tags = {
    Name = "mobile-photo-app-photo-upload"
  }
}

# Lambda function for photo metadata retrieval
resource "aws_lambda_function" "photo_get" {
  filename         = data.archive_file.photo_get_zip.output_path
  function_name    = "mobile-photo-app-photo-get"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_get.handler"
  runtime          = "python3.9"
  source_code_hash = data.archive_file.photo_get_zip.output_base64sha256

  tags = {
    Name = "mobile-photo-app-photo-get"
  }
}

# Lambda function for liking a photo
resource "aws_lambda_function" "photo_like" {
  filename         = data.archive_file.photo_like_zip.output_path
  function_name    = "mobile-photo-app-photo-like"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "photo_like.handler"
  runtime          = "python3.9"
  source_code_hash = data.archive_file.photo_like_zip.output_base64sha256

  tags = {
    Name = "mobile-photo-app-photo-like"
  }
}

# Archive for photo_upload lambda
data "archive_file" "photo_upload_zip" {
  type        = "zip"
  source_file = "photo_upload.py"
  output_path = "photo_upload.zip"
}

# Archive for photo_get lambda
data "archive_file" "photo_get_zip" {
  type        = "zip"
  source_file = "photo_get.py"
  output_path = "photo_get.zip"
}

# Archive for photo_like lambda
data "archive_file" "photo_like_zip" {
  type        = "zip"
  source_file = "photo_like.py"
  output_path = "photo_like.zip"
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "photo_api" {
  name = "mobile-photo-app-api"

  tags = {
    Name = "mobile-photo-app-api"
  }
}

# API Gateway resource for /photos
resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

# API Gateway resource for /photos/{photoId}
resource "aws_api_gateway_resource" "photo_id" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "{photoId}"
}

# API Gateway resource for /photos/{photoId}/like
resource "aws_api_gateway_resource" "photo_like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photo_id.id
  path_part   = "like"
}

# Integration and method for POST /photos (upload photo)
resource "aws_api_gateway_method" "post_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_integration" "post_photos_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.post_photos.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_upload.invoke_arn
}

# Integration and method for GET /photos/{photoId} (get photo metadata)
resource "aws_api_gateway_method" "get_photo" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photo_id.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_integration" "get_photo_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photo_id.id
  http_method = aws_api_gateway_method.get_photo.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_get.invoke_arn
}

# Integration and method for POST /photos/{photoId}/like (like a photo)
resource "aws_api_gateway_method" "post_photo_like" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photo_like.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito_authorizer.id
}

resource "aws_api_gateway_integration" "post_photo_like_integration" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photo_like.id
  http_method = aws_api_gateway_method.post_photo_like.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_like.invoke_arn
}

# Cognito authorizer for API Gateway
resource "aws_api_gateway_authorizer" "cognito_authorizer" {
  name            = "mobile-photo-app-cognito-authorizer"
  rest_api_id     = aws_api_gateway_rest_api.photo_api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

# Permissions for API Gateway to invoke Lambdas
resource "aws_lambda_permission" "allow_api_gateway_photo_upload" {
  statement_id  = "AllowAPIGatewayInvokePhotoUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_get" {
  statement_id  = "AllowAPIGatewayInvokePhotoGet"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_get.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos/*"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_like" {
  statement_id  = "AllowAPIGatewayInvokePhotoLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/*/like"
}

# Deployment of API Gateway
resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_photos_integration,
    aws_api_gateway_integration.get_photo_integration,
    aws_api_gateway_integration.post_photo_like_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  stage_name  = "prod"
}
