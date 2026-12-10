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
      Project = "PhotoAppBackend"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "photoapp-photo-storage-unique-123456"

  tags = {
    Name = "photo-storage"
  }
}

resource "aws_s3_bucket_acl" "photo_storage_acl" {
  bucket = aws_s3_bucket.photo_storage.id
  acl    = "private"
}

resource "aws_s3_bucket_versioning" "photo_storage_versioning" {
  bucket = aws_s3_bucket.photo_storage.id

  versioning_configuration {
    status = "Suspended"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photo_storage_sse" {
  bucket = aws_s3_bucket.photo_storage.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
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

  tags = {
    Name = "photos-table"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "photoapp_lambda_exec_role"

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

resource "aws_iam_policy" "lambda_policy" {
  name        = "photoapp_lambda_policy"
  description = "Policy for Lambda to access S3 and DynamoDB"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = "${aws_s3_bucket.photo_storage.arn}/*"
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query",
          "dynamodb:Scan"
        ],
        Resource = aws_dynamodb_table.photos.arn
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

resource "aws_lambda_function" "upload_photo" {
  function_name = "photoapp_upload_photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "upload_photo.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.upload_photo_zip.output_path
  source_code_hash = data.archive_file.upload_photo_zip.output_base64sha256

  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photo_storage.bucket
      TABLE_NAME  = aws_dynamodb_table.photos.name
    }
  }
}

data "archive_file" "upload_photo_zip" {
  type        = "zip"
  source_file = "upload_photo.py"
  output_path = "upload_photo.zip"
}

resource "aws_lambda_function" "browse_photos" {
  function_name = "photoapp_browse_photos"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "browse_photos.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.browse_photos_zip.output_path
  source_code_hash = data.archive_file.browse_photos_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }
}

data "archive_file" "browse_photos_zip" {
  type        = "zip"
  source_file = "browse_photos.py"
  output_path = "browse_photos.zip"
}

resource "aws_lambda_function" "like_photo" {
  function_name = "photoapp_like_photo"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "like_photo.handler"
  runtime       = "python3.9"

  filename         = data.archive_file.like_photo_zip.output_path
  source_code_hash = data.archive_file.like_photo_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }
}

data "archive_file" "like_photo_zip" {
  type        = "zip"
  source_file = "like_photo.py"
  output_path = "like_photo.zip"
}

resource "aws_api_gateway_rest_api" "photoapp_api" {
  name        = "photoapp-api"
  description = "API for photo app backend"
}

resource "aws_api_gateway_resource" "upload_resource" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  parent_id   = aws_api_gateway_rest_api.photoapp_api.root_resource_id
  path_part   = "upload"
}

resource "aws_api_gateway_resource" "browse_resource" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  parent_id   = aws_api_gateway_rest_api.photoapp_api.root_resource_id
  path_part   = "browse"
}

resource "aws_api_gateway_resource" "like_resource" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  parent_id   = aws_api_gateway_rest_api.photoapp_api.root_resource_id
  path_part   = "like"
}

resource "aws_api_gateway_method" "upload_post" {
  rest_api_id   = aws_api_gateway_rest_api.photoapp_api.id
  resource_id   = aws_api_gateway_resource.upload_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "browse_get" {
  rest_api_id   = aws_api_gateway_rest_api.photoapp_api.id
  resource_id   = aws_api_gateway_resource.browse_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "like_post" {
  rest_api_id   = aws_api_gateway_rest_api.photoapp_api.id
  resource_id   = aws_api_gateway_resource.like_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_lambda_permission" "upload_api" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photoapp_api.execution_arn}/*/POST/upload"
}

resource "aws_lambda_permission" "browse_api" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photoapp_api.execution_arn}/*/GET/browse"
}

resource "aws_lambda_permission" "like_api" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photoapp_api.execution_arn}/*/POST/like"
}

resource "aws_api_gateway_integration" "upload_integration" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  resource_id = aws_api_gateway_resource.upload_resource.id
  http_method = aws_api_gateway_method.upload_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_integration" "browse_integration" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  resource_id = aws_api_gateway_resource.browse_resource.id
  http_method = aws_api_gateway_method.browse_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse_photos.invoke_arn
}

resource "aws_api_gateway_integration" "like_integration" {
  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  resource_id = aws_api_gateway_resource.like_resource.id
  http_method = aws_api_gateway_method.like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

resource "aws_api_gateway_deployment" "photoapp_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.upload_integration,
    aws_api_gateway_integration.browse_integration,
    aws_api_gateway_integration.like_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.photoapp_api.id
  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.photoapp_api.id
  stage_name    = "prod"
  deployment_id = aws_api_gateway_deployment.photoapp_api_deployment.id
}
