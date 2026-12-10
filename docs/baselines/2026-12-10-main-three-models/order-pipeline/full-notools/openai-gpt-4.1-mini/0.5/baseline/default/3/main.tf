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

#########################
# SQS Queues
#########################
resource "aws_sqs_queue" "orders_dlq" {
  name                       = "orders-dlq"
  visibility_timeout_seconds = 30
  message_retention_seconds  = 1209600 # 14 days
}

resource "aws_sqs_queue" "orders" {
  name                       = "orders"
  visibility_timeout_seconds = 30
  message_retention_seconds  = 1209600 # 14 days

  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

#########################
# DynamoDB Table
#########################
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

#########################
# S3 Bucket
#########################
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  tags = {
    Name = "order-receipts"
  }
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

#########################
# IAM Roles and Policies
#########################

# 1. POST /orders Lambda Role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "sqs:SendMessage"
        ],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

# 2. Queue Consumer Lambda Role
resource "aws_iam_role" "orders_consumer_lambda_role" {
  name = "orders-consumer-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "orders_consumer_lambda_policy" {
  name = "orders-consumer-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:GetItem"
        ],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject"
        ],
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "orders_consumer_lambda_attach" {
  role       = aws_iam_role.orders_consumer_lambda_role.name
  policy_arn = aws_iam_policy.orders_consumer_lambda_policy.arn
}

# 3. GET /orders/{id} Lambda Role
resource "aws_iam_role" "get_order_lambda_role" {
  name = "get-order-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Effect = "Allow",
      Principal = {
        Service = "lambda.amazonaws.com"
      },
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "get_order_lambda_policy" {
  name = "get-order-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem"
        ],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:eu-central-1:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_order_lambda_attach" {
  role       = aws_iam_role.get_order_lambda_role.name
  policy_arn = aws_iam_policy.get_order_lambda_policy.arn
}

#########################
# Lambda Functions
#########################

# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = "python3.12"
  role          = aws_iam_role.post_orders_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.post_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.post_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  tags = {
    Name = "post-orders"
  }
}

data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_lambda.zip"
}

# Orders Consumer Lambda
resource "aws_lambda_function" "orders_consumer" {
  function_name = "orders-consumer"
  runtime       = "python3.12"
  role          = aws_iam_role.orders_consumer_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.orders_consumer_lambda_zip.output_path
  source_code_hash = data.archive_file.orders_consumer_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE_NAME  = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.order_receipts.bucket
    }
  }

  tags = {
    Name = "orders-consumer"
  }
}

data "archive_file" "orders_consumer_lambda_zip" {
  type        = "zip"
  source_file = "orders_consumer_handler.py"
  output_path = "orders_consumer_lambda.zip"
}

# GET /orders/{id} Lambda
resource "aws_lambda_function" "get_order" {
  function_name = "get-order"
  runtime       = "python3.12"
  role          = aws_iam_role.get_order_lambda_role.arn
  handler       = "handler.lambda_handler"

  filename         = data.archive_file.get_order_lambda_zip.output_path
  source_code_hash = data.archive_file.get_order_lambda_zip.output_base64sha256

  environment {
    variables = {
      DDB_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  tags = {
    Name = "get-order"
  }
}

data "archive_file" "get_order_lambda_zip" {
  type        = "zip"
  source_file = "get_order_handler.py"
  output_path = "get_order_lambda.zip"
}

#########################
# CloudWatch Log Groups
#########################
resource "aws_cloudwatch_log_group" "post_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "orders_consumer_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.orders_consumer.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_order_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_order.function_name}"
  retention_in_days = 14
}

#########################
# Lambda Event Source for orders consumer
#########################
resource "aws_lambda_event_source_mapping" "orders_queue_consumer" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.orders_consumer.arn
  batch_size                         = 10
  maximum_batching_window_in_seconds = 30
  enabled                            = true
}

#########################
# API Gateway REST API
#########################
resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

# Resource /orders
resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

# Resource /orders/{id}
resource "aws_api_gateway_resource" "orders_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

# Method POST /orders
resource "aws_api_gateway_method" "post_orders_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_resource.id
  http_method = aws_api_gateway_method.post_orders_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Method GET /orders/{id}
resource "aws_api_gateway_method" "get_order_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_order_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id_resource.id
  http_method = aws_api_gateway_method.get_order_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_order.invoke_arn
}

resource "aws_lambda_permission" "apigw_get_order" {
  statement_id  = "AllowAPIGatewayInvokeGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_order.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and Stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_order_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
}

resource "aws_api_gateway_stage" "orders_api_stage" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
  stage_name    = "prod"
}
