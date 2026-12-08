terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 4.54.0"
    }
  }
  required_version = ">= 1.3.0"
}

provider "aws" {
  region = "eu-west-1"
}

resource "aws_sqs_queue" "uploads" {
  name = "uploads"
  tags = {
    Name    = "uploads"
    Project = "upload-inbox"
  }
}

resource "aws_dynamodb_table" "uploads" {
  name         = "uploads"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  tags = {
    Name    = "uploads"
    Project = "upload-inbox"
  }
}

resource "aws_s3_bucket" "upload_manifests" {
  bucket = "upload-manifests"
  # Removed acl argument to fix deprecation warning
  tags = {
    Name    = "upload-manifests"
    Project = "upload-inbox"
  }
}

resource "aws_s3_bucket_acl" "upload_manifests_acl" {
  bucket = aws_s3_bucket.upload_manifests.id
  acl    = "private"
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "upload-inbox-lambda-exec-role"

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
    Name    = "upload-inbox-lambda-exec-role"
    Project = "upload-inbox"
  }
}

resource "aws_iam_policy" "lambda_exec_policy" {
  name = "upload-inbox-lambda-exec-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect = "Allow",
        Action = [
          "sqs:SendMessage",
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ],
        Resource = aws_sqs_queue.uploads.arn
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:Query"
        ],
        Resource = aws_dynamodb_table.uploads.arn
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject"
        ],
        Resource = "${aws_s3_bucket.upload_manifests.arn}/*"
      }
    ]
  })

  tags = {
    Name    = "upload-inbox-lambda-exec-policy"
    Project = "upload-inbox"
  }
}

resource "aws_iam_role_policy_attachment" "lambda_exec_attach" {
  role       = aws_iam_role.lambda_exec_role.name
  policy_arn = aws_iam_policy.lambda_exec_policy.arn
}

resource "aws_cloudwatch_log_group" "api_lambda_log_group" {
  name              = "/aws/lambda/api_lambda"
  retention_in_days = 14
  tags = {
    Name    = "api_lambda_log_group"
    Project = "upload-inbox"
  }
}

resource "aws_cloudwatch_log_group" "processor_lambda_log_group" {
  name              = "/aws/lambda/processor_lambda"
  retention_in_days = 14
  tags = {
    Name    = "processor_lambda_log_group"
    Project = "upload-inbox"
  }
}

data "archive_file" "api_lambda_zip" {
  type        = "zip"
  source_file = "api_lambda.py"
  output_path = "api_lambda.zip"
}

resource "aws_lambda_function" "api_lambda" {
  function_name    = "api_lambda"
  runtime          = "python3.9"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "api_lambda.handler"
  filename         = data.archive_file.api_lambda_zip.output_path
  source_code_hash = data.archive_file.api_lambda_zip.output_base64sha256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.uploads.id
    }
  }

  tags = {
    Name    = "api_lambda"
    Project = "upload-inbox"
  }
}

data "archive_file" "processor_lambda_zip" {
  type        = "zip"
  source_file = "processor_lambda.py"
  output_path = "processor_lambda.zip"
}

resource "aws_lambda_function" "processor_lambda" {
  function_name    = "processor_lambda"
  runtime          = "python3.9"
  role             = aws_iam_role.lambda_exec_role.arn
  handler          = "processor_lambda.handler"
  filename         = data.archive_file.processor_lambda_zip.output_path
  source_code_hash = data.archive_file.processor_lambda_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.uploads.name
      BUCKET_NAME = aws_s3_bucket.upload_manifests.bucket
    }
  }

  tags = {
    Name    = "processor_lambda"
    Project = "upload-inbox"
  }
}

resource "aws_lambda_event_source_mapping" "processor_lambda_sqs" {
  event_source_arn = aws_sqs_queue.uploads.arn
  function_name    = aws_lambda_function.processor_lambda.arn
  batch_size       = 10
  enabled          = true
}

resource "aws_api_gateway_rest_api" "upload_api" {
  name        = "upload-api"
  description = "REST API for upload inbox"
  tags = {
    Name    = "upload-api"
    Project = "upload-inbox"
  }
}

resource "aws_api_gateway_resource" "uploads" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_rest_api.upload_api.root_resource_id
  path_part   = "uploads"
}

resource "aws_api_gateway_resource" "upload_id" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  parent_id   = aws_api_gateway_resource.uploads.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "post_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "get_uploads" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.uploads.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "get_upload_id" {
  rest_api_id   = aws_api_gateway_rest_api.upload_api.id
  resource_id   = aws_api_gateway_resource.upload_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.post_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "get_uploads_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.uploads.id
  http_method = aws_api_gateway_method.get_uploads.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_api_gateway_integration" "get_upload_id_lambda" {
  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  resource_id = aws_api_gateway_resource.upload_id.id
  http_method = aws_api_gateway_method.get_upload_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.api_lambda.invoke_arn
}

resource "aws_lambda_permission" "api_gateway_invoke" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.upload_api.execution_arn}/*/*"
}

resource "aws_api_gateway_deployment" "upload_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_uploads_lambda,
    aws_api_gateway_integration.get_uploads_lambda,
    aws_api_gateway_integration.get_upload_id_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.upload_api.id
  stage_name  = "prod"
  # Removed tags to fix unsupported argument error
}
