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
      Project = "mobile-photo-app"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "mobile-photo-app-photo-storage"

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
    Name = "photo-storage"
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
  name         = "mobile-photo-app-photos"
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
    Name = "photo-metadata"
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

resource "aws_iam_policy" "lambda_policy" {
  name = "mobile-photo-app-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Scan"
        ],
        Resource = aws_dynamodb_table.photos.arn
      },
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

# Lambda function source files and archives

resource "null_resource" "lambda_build" {
  triggers = {
    # dummy trigger to force rebuild if source changes
    upload_handler_sha = filesha256("upload_handler.py")
    browse_handler_sha = filesha256("browse_handler.py")
    like_handler_sha   = filesha256("like_handler.py")
  }

  provisioner "local-exec" {
    command = <<EOT
zip upload_handler.zip upload_handler.py
zip browse_handler.zip browse_handler.py
zip like_handler.zip like_handler.py
EOT
  }
}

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

resource "aws_lambda_function" "upload" {
  filename         = data.archive_file.upload_lambda_zip.output_path
  function_name    = "mobile-photo-app-upload"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "upload_handler.lambda_handler"
  source_code_hash = data.archive_file.upload_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  timeout          = 10
  tags = {
    Name = "upload-lambda"
  }
}

resource "aws_lambda_function" "browse" {
  filename         = data.archive_file.browse_lambda_zip.output_path
  function_name    = "mobile-photo-app-browse"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "browse_handler.lambda_handler"
  source_code_hash = data.archive_file.browse_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  timeout          = 10
  tags = {
    Name = "browse-lambda"
  }
}

resource "aws_lambda_function" "like" {
  filename         = data.archive_file.like_lambda_zip.output_path
  function_name    = "mobile-photo-app-like"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "like_handler.lambda_handler"
  source_code_hash = data.archive_file.like_lambda_zip.output_base64sha256
  runtime          = "python3.9"
  timeout          = 10
  tags = {
    Name = "like-lambda"
  }
}

resource "aws_api_gateway_rest_api" "api" {
  name        = "mobile-photo-app-api"
  description = "API Gateway for mobile photo app backend"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_resource" "likes" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "likes"
}

# Method and integration for upload POST /photos
resource "aws_api_gateway_method" "upload_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "upload_post_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.upload_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload.invoke_arn
}

# Method and integration for browse GET /photos
resource "aws_api_gateway_method" "browse_get" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "browse_get_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.browse_get.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse.invoke_arn
}

# Method and integration for liking POST /photos/likes
resource "aws_api_gateway_method" "like_post" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.likes.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "like_post_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.likes.id
  http_method             = aws_api_gateway_method.like_post.http_method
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
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/POST/photos/likes"
}

resource "aws_api_gateway_deployment" "api_deployment" {
  depends_on = [
    aws_api_gateway_integration.upload_post_lambda,
    aws_api_gateway_integration.browse_get_lambda,
    aws_api_gateway_integration.like_post_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.api.id
  stage_name  = "prod"
}
