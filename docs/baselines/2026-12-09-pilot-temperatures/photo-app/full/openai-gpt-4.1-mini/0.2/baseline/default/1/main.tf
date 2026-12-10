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
      Project = "MobilePhotoSharingApp"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "mobile-photo-sharing-app-photos"

  tags = {
    Name = "PhotoStorageBucket"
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

resource "aws_dynamodb_table" "photo_metadata" {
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
    Name = "PhotoMetadataTable"
  }
}

resource "aws_cognito_user_pool" "user_pool" {
  name = "MobilePhotoSharingUserPool"

  username_attributes = ["email"]

  auto_verified_attributes = ["email"]
}

resource "aws_cognito_user_pool_client" "user_pool_client" {
  name         = "MobilePhotoSharingUserPoolClient"
  user_pool_id = aws_cognito_user_pool.user_pool.id

  explicit_auth_flows = ["ALLOW_USER_PASSWORD_AUTH", "ALLOW_REFRESH_TOKEN_AUTH", "ALLOW_USER_SRP_AUTH"]

  prevent_user_existence_errors = "ENABLED"
}

data "archive_file" "upload_photo_zip" {
  type        = "zip"
  source_dir  = "./upload_photo"
  output_path = "./upload_photo.zip"
}

resource "aws_lambda_function" "upload_photo" {
  function_name = "UploadPhotoFunction"
  role          = aws_iam_role.lambda_exec.arn
  handler       = "upload_photo.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_photo_zip.output_path
  source_code_hash = data.archive_file.upload_photo_zip.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_storage.bucket
      DDB_TABLE    = aws_dynamodb_table.photo_metadata.name
    }
  }
}

data "archive_file" "browse_photos_zip" {
  type        = "zip"
  source_dir  = "./browse_photos"
  output_path = "./browse_photos.zip"
}

resource "aws_lambda_function" "browse_photos" {
  function_name = "BrowsePhotosFunction"
  role          = aws_iam_role.lambda_exec.arn
  handler       = "browse_photos.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_photos_zip.output_path
  source_code_hash = data.archive_file.browse_photos_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE = aws_dynamodb_table.photo_metadata.name
    }
  }
}

data "archive_file" "like_photo_zip" {
  type        = "zip"
  source_dir  = "./like_photo"
  output_path = "./like_photo.zip"
}

resource "aws_lambda_function" "like_photo" {
  function_name = "LikePhotoFunction"
  role          = aws_iam_role.lambda_exec.arn
  handler       = "like_photo.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.like_photo_zip.output_path
  source_code_hash = data.archive_file.like_photo_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE = aws_dynamodb_table.photo_metadata.name
    }
  }
}

resource "aws_iam_role" "lambda_exec" {
  name = "lambda_exec_role"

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
  name = "lambda_policy"
  role = aws_iam_role.lambda_exec.id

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
        Resource = aws_dynamodb_table.photo_metadata.arn
      }
    ]
  })
}

resource "aws_api_gateway_rest_api" "api" {
  name = "MobilePhotoSharingAPI"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_method" "photos_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_resource" "photos_like" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "photos_like_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos_like.id
  http_method   = "POST"
  authorization = "COGNITO_USER_POOLS"
  authorizer_id = aws_api_gateway_authorizer.cognito.id
}

resource "aws_api_gateway_integration" "upload_photo_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_integration" "browse_photos_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse_photos.invoke_arn
}

resource "aws_api_gateway_integration" "like_photo_integration" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  resource_id = aws_api_gateway_resource.photos_like.id
  http_method = aws_api_gateway_method.photos_like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

resource "aws_lambda_permission" "apigw_upload_photo" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "apigw_browse_photos" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "apigw_like_photo" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_deployment" "api_deployment" {
  depends_on = [
    aws_api_gateway_integration.upload_photo_integration,
    aws_api_gateway_integration.browse_photos_integration,
    aws_api_gateway_integration.like_photo_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.api.id
  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "prod" {
  stage_name    = "prod"
  rest_api_id   = aws_api_gateway_rest_api.api.id
  deployment_id = aws_api_gateway_deployment.api_deployment.id
}

resource "aws_api_gateway_authorizer" "cognito" {
  name            = "CognitoAuthorizer"
  rest_api_id     = aws_api_gateway_rest_api.api.id
  identity_source = "method.request.header.Authorization"
  type            = "COGNITO_USER_POOLS"
  provider_arns   = [aws_cognito_user_pool.user_pool.arn]
}

resource "aws_cloudfront_distribution" "photo_distribution" {
  origin {
    domain_name = aws_s3_bucket.photo_storage.bucket_regional_domain_name
    origin_id   = "S3-photo-storage"

    s3_origin_config {
      origin_access_identity = ""
    }
  }

  enabled             = true
  is_ipv6_enabled     = true
  default_root_object = ""

  default_cache_behavior {
    allowed_methods  = ["GET", "HEAD"]
    cached_methods   = ["GET", "HEAD"]
    target_origin_id = "S3-photo-storage"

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

  tags = {
    Name = "PhotoCloudFrontDistribution"
  }
}
