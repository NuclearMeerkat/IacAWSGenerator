terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source = "hashicorp/archive"
    }
  }
  required_version = ">= 1.0"
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

resource "aws_sqs_queue" "orders_dlq" {
  name                       = "orders-dlq"
  visibility_timeout_seconds = 30
}

resource "aws_sqs_queue" "orders" {
  name                       = "orders"
  visibility_timeout_seconds = 30
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  public_access_block {
    block_public_acls       = true
    block_public_policy     = true
    ignore_public_acls      = true
    restrict_public_buckets = true
  }
}

// POST /orders Lambda
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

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

resource "aws_iam_role_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  role = aws_iam_role.post_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "sqs:SendMessage"
        ]
        Resource = aws_sqs_queue.orders.arn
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

data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_lambda.zip"
}

resource "aws_lambda_function" "post_orders_lambda" {
  function_name = "post-orders-lambda"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "post_orders_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.post_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.post_orders_lambda_zip.output_base64sha256

  tracing_config {
    mode = "PassThrough"
  }

  architectures = ["x86_64"]
}

resource "aws_lambda_function_event_invoke_config" "post_orders_log_retention" {
  function_name          = aws_lambda_function.post_orders_lambda.function_name
  maximum_retry_attempts = 0
  destination_config {}
  maximum_event_age_in_seconds = 60
}

resource "aws_cloudwatch_log_group" "post_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders_lambda.function_name}"
  retention_in_days = 14
}

// Consumer Lambda IAM Role
resource "aws_iam_role" "consumer_lambda_role" {
  name = "consumer-lambda-role"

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

resource "aws_iam_role_policy" "consumer_lambda_policy" {
  name = "consumer-lambda-policy"
  role = aws_iam_role.consumer_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem"
        ]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject"
        ]
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "sqs:ReceiveMessage",
          "sqs:DeleteMessage",
          "sqs:GetQueueAttributes"
        ]
        Resource = aws_sqs_queue.orders.arn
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

data "archive_file" "consumer_lambda_zip" {
  type        = "zip"
  source_file = "consumer_handler.py"
  output_path = "consumer_lambda.zip"
}

resource "aws_lambda_function" "consumer_lambda" {
  function_name = "consumer-lambda"
  role          = aws_iam_role.consumer_lambda_role.arn
  handler       = "consumer_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.consumer_lambda_zip.output_path
  source_code_hash = data.archive_file.consumer_lambda_zip.output_base64sha256

  event_source_mapping {
    event_source_arn  = aws_sqs_queue.orders.arn
    starting_position = "LATEST"
    batch_size        = 10
    enabled           = true
  }

  tracing_config {
    mode = "PassThrough"
  }

  architectures = ["x86_64"]
}

resource "aws_cloudwatch_log_group" "consumer_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.consumer_lambda.function_name}"
  retention_in_days = 14
}

// GET /orders/{id} Lambda
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = "sts:AssumeRole"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })
}

resource "aws_iam_role_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"
  role = aws_iam_role.get_orders_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "dynamodb:GetItem"
        ]
        Resource = aws_dynamodb_table.orders.arn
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

data "archive_file" "get_orders_lambda_zip" {
  type        = "zip"
  source_file = "get_orders_handler.py"
  output_path = "get_orders_lambda.zip"
}

resource "aws_lambda_function" "get_orders_lambda" {
  function_name = "get-orders-lambda"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "get_orders_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.get_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.get_orders_lambda_zip.output_base64sha256

  tracing_config {
    mode = "PassThrough"
  }

  architectures = ["x86_64"]
}

resource "aws_cloudwatch_log_group" "get_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders_lambda.function_name}"
  retention_in_days = 14
}

resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "orders_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_lambda_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_resource.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders_lambda.invoke_arn
}

resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_lambda_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_id_resource.id
  http_method             = aws_api_gateway_method.get_orders_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders_lambda.invoke_arn
}

resource "aws_lambda_permission" "post_orders_api_gateway" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "get_orders_api_gateway" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda_integration,
    aws_api_gateway_integration.get_orders_lambda_integration
  ]
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}
