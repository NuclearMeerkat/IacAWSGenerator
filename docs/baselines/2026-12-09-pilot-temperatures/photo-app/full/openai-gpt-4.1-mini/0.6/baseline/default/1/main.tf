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
      Project = "MobilePhotoApp"
    }
  }
}

# S3 bucket for photo storage
resource "aws_s3_bucket" "photo_bucket" {
  bucket = "mobile-photo-app-uploads-unique-123456" # Change to a unique bucket name
}

resource "aws_s3_bucket_acl" "photo_bucket_acl" {
  bucket = aws_s3_bucket.photo_bucket.id
  acl    = "private"
}

resource "aws_s3_bucket_versioning" "photo_bucket_versioning" {
  bucket = aws_s3_bucket.photo_bucket.id
  versioning_configuration {
    status = "Suspended"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photo_bucket_sse" {
  bucket = aws_s3_bucket.photo_bucket.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_public_access_block" "photo_bucket_block" {
  bucket                  = aws_s3_bucket.photo_bucket.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_lifecycle_configuration" "photo_bucket_lifecycle" {
  bucket = aws_s3_bucket.photo_bucket.id

  rule {
    id     = "ExpireOldObjects"
    status = "Enabled"

    expiration {
      days = 365
    }
  }
}

# DynamoDB table for photo metadata
resource "aws_dynamodb_table" "photo_metadata" {
  name         = "photo_metadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  attribute {
    name = "uploader"
    type = "S"
  }

  attribute {
    name = "upload_timestamp"
    type = "S"
  }

  tags = {
    Name = "photo_metadata"
  }
}

# DynamoDB table for likes
resource "aws_dynamodb_table" "photo_likes" {
  name         = "photo_likes"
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

  tags = {
    Name = "photo_likes"
  }
}

# IAM role for Lambda functions
resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile_photo_app_lambda_role"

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

# IAM policy for Lambda to access DynamoDB and S3
resource "aws_iam_policy" "lambda_policy" {
  name = "mobile_photo_app_lambda_policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ],
        Resource = [
          aws_dynamodb_table.photo_metadata.arn,
          aws_dynamodb_table.photo_likes.arn
        ]
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = "${aws_s3_bucket.photo_bucket.arn}/*"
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

# Lambda function for photo upload
resource "aws_lambda_function" "photo_upload" {
  function_name = "photo_upload"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "photo_upload.handler"
  runtime       = "python3.9"

  # Placeholder filename and source_code_hash until deployment package is created
  filename         = ""
  source_code_hash = ""

  environment {
    variables = {
      PHOTO_BUCKET         = aws_s3_bucket.photo_bucket.bucket
      PHOTO_METADATA_TABLE = aws_dynamodb_table.photo_metadata.name
    }
  }
}

# Lambda function for browsing photos
resource "aws_lambda_function" "photo_browse" {
  function_name = "photo_browse"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "photo_browse.handler"
  runtime       = "python3.9"

  # Placeholder filename and source_code_hash until deployment package is created
  filename         = ""
  source_code_hash = ""

  environment {
    variables = {
      PHOTO_METADATA_TABLE = aws_dynamodb_table.photo_metadata.name
      PHOTO_BUCKET         = aws_s3_bucket.photo_bucket.bucket
    }
  }
}

# Lambda function for liking photos
resource "aws_lambda_function" "photo_like" {
  function_name = "photo_like"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "photo_like.handler"
  runtime       = "python3.9"

  # Placeholder filename and source_code_hash until deployment package is created
  filename         = ""
  source_code_hash = ""

  environment {
    variables = {
      PHOTO_LIKES_TABLE = aws_dynamodb_table.photo_likes.name
    }
  }
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "photo_api" {
  name        = "photo_api"
  description = "Mobile photo app API"
}

# Resource /photos
resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

# POST /photos for photo upload
resource "aws_api_gateway_method" "post_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_photos_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.post_photos.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_upload.invoke_arn
}

# GET /photos for browsing photos
resource "aws_api_gateway_method" "get_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_photos_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.get_photos.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_browse.invoke_arn
}

# Resource /photos/{photo_id}
resource "aws_api_gateway_resource" "photo_id" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "{photo_id}"
}

# Resource /photos/{photo_id}/like
resource "aws_api_gateway_resource" "photo_like_action" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photo_id.id
  path_part   = "like"
}

# POST /photos/{photo_id}/like for liking a photo
resource "aws_api_gateway_method" "post_photo_like" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photo_like_action.id
  http_method   = "POST"
  authorization = "NONE"
  request_parameters = {
    "method.request.path.photo_id" = true
  }
}

resource "aws_api_gateway_integration" "post_photo_like_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photo_like_action.id
  http_method = aws_api_gateway_method.post_photo_like.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.photo_like.invoke_arn

  request_parameters = {
    "integration.request.path.photo_id" = "method.request.path.photo_id"
  }
}

# Lambda permission for API Gateway invocation
resource "aws_lambda_permission" "allow_api_gateway_photo_upload" {
  statement_id  = "AllowAPIGatewayInvokePhotoUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_browse" {
  statement_id  = "AllowAPIGatewayInvokePhotoBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "allow_api_gateway_photo_like" {
  statement_id  = "AllowAPIGatewayInvokePhotoLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/*/like"
}

# Deployment
resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_photos_lambda,
    aws_api_gateway_integration.get_photos_lambda,
    aws_api_gateway_integration.post_photo_like_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  triggers = {
    redeployment = sha1(jsonencode([aws_api_gateway_method.post_photos.id, aws_api_gateway_method.get_photos.id, aws_api_gateway_method.post_photo_like.id]))
  }
}

# Stage
resource "aws_api_gateway_stage" "photo_api_stage" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  deployment_id = aws_api_gateway_deployment.photo_api_deployment.id
  stage_name    = "prod"
}
