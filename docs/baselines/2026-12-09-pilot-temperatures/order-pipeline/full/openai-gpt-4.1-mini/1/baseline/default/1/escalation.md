# Escalation

Outcome: GateFailed

## Remaining issues
- validate main.tf:248 [error] Error in function call: Error in function call. Call to function "filebase64sha256" failed: open handler_post_orders.py: The system cannot find the file specified..
- validate main.tf:261 [error] Error in function call: Error in function call. Call to function "filebase64sha256" failed: open handler_process_orders.py: The system cannot find the file specified..
- validate main.tf:292 [error] Error in function call: Error in function call. Call to function "filebase64sha256" failed: open handler_get_orders.py: The system cannot find the file specified..
Advisory findings: 38.

## Last attempt

### main.tf
terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

###############################
# SQS Queues
###############################

resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

###############################
# DynamoDB Table
###############################

resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

###############################
# S3 Bucket
###############################

resource "aws_s3_bucket" "order_receipts" {
  bucket        = "order-receipts"
  force_destroy = false
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket = aws_s3_bucket.order_receipts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

###############################
# IAM Roles and Policies
###############################

# Role and policy for Lambda 1: POST /orders enqueue orders
resource "aws_iam_role" "lambda_post_orders_role" {
  name = "lambda_post_orders_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
        Action = "sts:AssumeRole"
      }
    ]
  })
}

resource "aws_iam_policy" "lambda_post_orders_policy" {
  name = "lambda_post_orders_policy"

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

resource "aws_iam_role_policy_attachment" "lambda_post_orders_attach" {
  role       = aws_iam_role.lambda_post_orders_role.name
  policy_arn = aws_iam_policy.lambda_post_orders_policy.arn
}

# Role and policy for Lambda 2: consume SQS, write DynamoDB & S3
resource "aws_iam_role" "lambda_process_orders_role" {
  name = "lambda_process_orders_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
        Action = "sts:AssumeRole"
      }
    ]
  })
}

resource "aws_iam_policy" "lambda_process_orders_policy" {
  name = "lambda_process_orders_policy"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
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
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "lambda_process_orders_attach" {
  role       = aws_iam_role.lambda_process_orders_role.name
  policy_arn = aws_iam_policy.lambda_process_orders_policy.arn
}

# Role and policy for Lambda 3: GET /orders/{id} reading DynamoDB
resource "aws_iam_role" "lambda_get_orders_role" {
  name = "lambda_get_orders_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
        Action = "sts:AssumeRole"
      }
    ]
  })
}

resource "aws_iam_policy" "lambda_get_orders_policy" {
  name = "lambda_get_orders_policy"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "dynamodb:GetItem",
          "dynamodb:Query"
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

resource "aws_iam_role_policy_attachment" "lambda_get_orders_attach" {
  role       = aws_iam_role.lambda_get_orders_role.name
  policy_arn = aws_iam_policy.lambda_get_orders_policy.arn
}

###############################
# Lambda functions
###############################

# Lambda 1: POST /orders handler (enqueue orders to SQS)
resource "aws_lambda_function" "lambda_post_orders" {
  function_name = "lambda_post_orders"
  role          = aws_iam_role.lambda_post_orders_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  source_code_hash = filebase64sha256("handler_post_orders.py")

  filename = "post_orders.zip"
  # Use archive_file data resource if deployment package creation were included
}

# Lambda 2: consumer Lambda for SQS, writes DynamoDB and S3
resource "aws_lambda_function" "lambda_process_orders" {
  function_name = "lambda_process_orders"
  role          = aws_iam_role.lambda_process_orders_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  source_code_hash = filebase64sha256("handler_process_orders.py")

  filename = "process_orders.zip"

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
      S3_BUCKET      = aws_s3_bucket.order_receipts.bucket
    }
  }

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_lambda_event_source_mapping" "orders_queue_event" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.lambda_process_orders.arn
  batch_size                         = 10
  maximum_batching_window_in_seconds = 10
  enabled                            = true
}

# Lambda 3: GET /orders/{id} handler reading DynamoDB
resource "aws_lambda_function" "lambda_get_orders" {
  function_name = "lambda_get_orders"
  role          = aws_iam_role.lambda_get_orders_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"

  source_code_hash = filebase64sha256("handler_get_orders.py")

  filename = "get_orders.zip"

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
    }
  }

  lifecycle {
    create_before_destroy = true
  }
}

###############################
# CloudWatch Log groups with retention 14 days
###############################

resource "aws_cloudwatch_log_group" "lambda_post_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.lambda_post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "lambda_process_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.lambda_process_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "lambda_get_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.lambda_get_orders.function_name}"
  retention_in_days = 14
}

###############################
# API Gateway REST API
###############################

resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_resource" "order_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "get_order_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.order_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
  request_parameters = {
    "method.request.path.id" = true
  }
}

# Lambda integrations

resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_resource.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.lambda_post_orders.invoke_arn
}

resource "aws_api_gateway_integration" "get_order_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.order_id_resource.id
  http_method             = aws_api_gateway_method.get_order_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.lambda_get_orders.invoke_arn
}

# Permissions for API Gateway to invoke Lambdas

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.lambda_post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.lambda_get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

