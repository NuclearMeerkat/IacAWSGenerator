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
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

# Dead-letter queue
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

# Main SQS queue with DLQ
resource "aws_sqs_queue" "orders" {
  name = "orders"
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

# DynamoDB table
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

# S3 bucket for JSON receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_acl" "order_receipts_acl" {
  bucket = aws_s3_bucket.order_receipts.id
  acl    = "private"
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket = aws_s3_bucket.order_receipts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM roles and policies

# POST /orders Lambda role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"
  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name        = "post-orders-lambda-policy"
  description = "Allow send message to orders SQS queue and write logs"
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action   = ["sqs:SendMessage"],
        Effect   = "Allow",
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Effect   = "Allow",
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

# Consumer Lambda role
resource "aws_iam_role" "consumer_lambda_role" {
  name = "consumer-lambda-role"
  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "consumer_lambda_policy" {
  name        = "consumer-lambda-policy"
  description = "Allow read from orders SQS, write to DynamoDB orders table, put objects to order-receipts bucket, and write logs"
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"],
        Effect   = "Allow",
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Action   = ["dynamodb:PutItem"],
        Effect   = "Allow",
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Action   = ["s3:PutObject"],
        Effect   = "Allow",
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Effect   = "Allow",
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "consumer_lambda_attach" {
  role       = aws_iam_role.consumer_lambda_role.name
  policy_arn = aws_iam_policy.consumer_lambda_policy.arn
}

# GET /orders/{id} Lambda role
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"
  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action    = "sts:AssumeRole"
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_policy" "get_orders_lambda_policy" {
  name        = "get-orders-lambda-policy"
  description = "Allow read item from DynamoDB orders table and write logs"
  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action   = ["dynamodb:GetItem"],
        Effect   = "Allow",
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Effect   = "Allow",
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

# Lambda functions

locals {
  lambda_runtime = "python3.12"
}

# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = local.lambda_runtime
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.post_orders_lambda.output_path
  source_code_hash = data.archive_file.post_orders_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  tags = {
    Name = "post-orders"
  }

  depends_on = [aws_cloudwatch_log_group.post_orders_logs]
}

data "archive_file" "post_orders_lambda" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_lambda.zip"
}

resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/post-orders"
  retention_in_days = 14
}

# Consumer Lambda
resource "aws_lambda_function" "consumer" {
  function_name = "orders-consumer"
  runtime       = local.lambda_runtime
  role          = aws_iam_role.consumer_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.consumer_lambda.output_path
  source_code_hash = data.archive_file.consumer_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET   = aws_s3_bucket.order_receipts.bucket
    }
  }

  tags = {
    Name = "orders-consumer"
  }

  depends_on = [aws_cloudwatch_log_group.consumer_logs]
}

data "archive_file" "consumer_lambda" {
  type        = "zip"
  source_file = "consumer_handler.py"
  output_path = "consumer_lambda.zip"
}

resource "aws_cloudwatch_log_group" "consumer_logs" {
  name              = "/aws/lambda/orders-consumer"
  retention_in_days = 14
}

# Event source mapping for consumer Lambda
resource "aws_lambda_event_source_mapping" "consumer_sqs_trigger" {
  event_source_arn       = aws_sqs_queue.orders.arn
  function_name          = aws_lambda_function.consumer.arn
  batch_size             = 10
  enabled                = true
  maximum_retry_attempts = 2
}

# GET /orders/{id} Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  runtime       = local.lambda_runtime
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.get_orders_lambda.output_path
  source_code_hash = data.archive_file.get_orders_lambda.output_base64sha256

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  tags = {
    Name = "get-orders"
  }

  depends_on = [aws_cloudwatch_log_group.get_orders_logs]
}

data "archive_file" "get_orders_lambda" {
  type        = "zip"
  source_file = "get_orders_handler.py"
  output_path = "get_orders_lambda.zip"
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/get-orders"
  retention_in_days = 14
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "order_api" {
  name = "order-api"
}

# Resource /orders
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_rest_api.order_api.root_resource_id
  path_part   = "orders"
}

# Resource /orders/{id}
resource "aws_api_gateway_resource" "orders_id" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

# POST /orders method
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id             = aws_api_gateway_rest_api.order_api.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowExecutionFromAPIGatewayPostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/POST/orders"
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_id_integration" {
  rest_api_id             = aws_api_gateway_rest_api.order_api.id
  resource_id             = aws_api_gateway_resource.orders_id.id
  http_method             = aws_api_gateway_method.get_orders_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

resource "aws_lambda_permission" "apigw_get_orders_id" {
  statement_id  = "AllowExecutionFromAPIGatewayGetOrdersId"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/GET/orders/*"
}

# Deployment and stage
resource "aws_api_gateway_deployment" "order_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_orders_id_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.order_api.id
  triggers = {
    redeployment = timestamp()
  }
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  stage_name    = "prod"
  deployment_id = aws_api_gateway_deployment.order_api_deployment.id
}
