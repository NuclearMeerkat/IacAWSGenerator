terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.0"
    }
  }
}

provider "aws" {
  region = "us-east-1"
  default_tags {
    tags = {
      Project = "PhotoApp"
    }
  }
}

# S3 Bucket for photos
resource "aws_s3_bucket" "photos" {
  bucket_prefix = "photo-app-photos-"
  tags = {
    Name = "PhotoAppPhotos"
  }
}

resource "aws_s3_bucket_public_access_block" "photos_public_access_block" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# DynamoDB Table for metadata and likes
resource "aws_dynamodb_table" "metadata" {
  name         = "PhotoMetadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoId"

  attribute {
    name = "PhotoId"
    type = "S"
  }

  tags = {
    Name = "PhotoMetadata"
  }
}

# Cognito User Pool
resource "aws_cognito_user_pool" "users" {
  name = "photo-app-users"
  tags = {
    Name = "PhotoAppUsers"
  }
}

# Lambda IAM Role and Policy
resource "aws_iam_role" "lambda_exec" {
  name = "photo_app_lambda_exec_role"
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
    Name = "PhotoAppLambdaRole"
  }
}

resource "aws_iam_policy" "lambda_policy" {
  name        = "photo_app_lambda_policy"
  description = "IAM policy for Photo App Lambdas"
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
        Resource = "arn:aws:logs:us-east-1:*:log-group:/aws/lambda/*"
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject"
        ]
        Resource = "${aws_s3_bucket.photos.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:Scan",
          "dynamodb:UpdateItem"
        ]
        Resource = aws_dynamodb_table.metadata.arn
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "lambda_policy_attach" {
  role       = aws_iam_role.lambda_exec.name
  policy_arn = aws_iam_policy.lambda_policy.arn
}

# Lambda Deployment Package
data "archive_file" "lambda_zip" {
  type        = "zip"
  source_file = "handler.py"
  output_path = "lambda_function.zip"
}

# Lambda Functions
resource "aws_lambda_function" "upload" {
  function_name    = "photo_app_upload"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "handler.upload"
  runtime          = "python3.9"
  filename         = data.archive_file.lambda_zip.output_path
  source_code_hash = data.archive_file.lambda_zip.output_base64sha256
  environment {
    variables = {
      BUCKET_NAME = aws_s3_bucket.photos.bucket
      TABLE_NAME  = aws_dynamodb_table.metadata.name
    }
  }
  tags = {
    Name = "PhotoAppUpload"
  }
}

resource "aws_lambda_function" "browse" {
  function_name    = "photo_app_browse"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "handler.browse"
  runtime          = "python3.9"
  filename         = data.archive_file.lambda_zip.output_path
  source_code_hash = data.archive_file.lambda_zip.output_base64sha256
  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.metadata.name
    }
  }
  tags = {
    Name = "PhotoAppBrowse"
  }
}

resource "aws_lambda_function" "like" {
  function_name    = "photo_app_like"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "handler.like"
  runtime          = "python3.9"
  filename         = data.archive_file.lambda_zip.output_path
  source_code_hash = data.archive_file.lambda_zip.output_base64sha256
  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.metadata.name
    }
  }
  tags = {
    Name = "PhotoAppLike"
  }
}

# API Gateway
resource "aws_api_gateway_rest_api" "api" {
  name = "photo-app-api"
  tags = {
    Name = "PhotoAppAPI"
  }
}

# Upload Endpoint
resource "aws_api_gateway_resource" "upload" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "upload"
}

resource "aws_api_gateway_method" "upload" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.upload.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "upload" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.upload.id
  http_method             = aws_api_gateway_method.upload.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload.invoke_arn
}

# Browse Endpoint
resource "aws_api_gateway_resource" "browse" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "browse"
}

resource "aws_api_gateway_method" "browse" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.browse.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "browse" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.browse.id
  http_method             = aws_api_gateway_method.browse.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse.invoke_arn
}

# Like Endpoint
resource "aws_api_gateway_resource" "like" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "like"
}

resource "aws_api_gateway_method" "like" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "like" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.like.id
  http_method             = aws_api_gateway_method.like.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like.invoke_arn
}

# API Gateway Deployment
resource "aws_api_gateway_deployment" "api" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  depends_on = [
    aws_api_gateway_integration.upload,
    aws_api_gateway_integration.browse,
    aws_api_gateway_integration.like
  ]
}

resource "aws_api_gateway_stage" "prod" {
  deployment_id = aws_api_gateway_deployment.api.id
  rest_api_id   = aws_api_gateway_rest_api.api.id
  stage_name    = "prod"
  tags = {
    Name = "PhotoAppProdStage"
  }
}

# Lambda Permissions for API Gateway
resource "aws_lambda_permission" "upload" {
  statement_id  = "AllowAPIGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "browse" {
  statement_id  = "AllowAPIGatewayInvokeBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like" {
  statement_id  = "AllowAPIGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/*/*"
}
