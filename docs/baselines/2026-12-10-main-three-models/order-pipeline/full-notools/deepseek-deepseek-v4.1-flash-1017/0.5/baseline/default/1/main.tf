terraform {
  required_version = ">= 1.0"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.0"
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

# ---------------------------------------------------------------------------
# Lambda deployment packages
# ---------------------------------------------------------------------------

data "archive_file" "order_post" {
  type        = "zip"
  source_file = "${path.module}/handler_post.py"
  output_path = "${path.module}/order_post.zip"
}

data "archive_file" "order_consumer" {
  type        = "zip"
  source_file = "${path.module}/handler_consumer.py"
  output_path = "${path.module}/order_consumer.zip"
}

data "archive_file" "order_get" {
  type        = "zip"
  source_file = "${path.module}/handler_get.py"
  output_path = "${path.module}/order_get.zip"
}

# ---------------------------------------------------------------------------
# SQS: orders + orders-dlq
# ---------------------------------------------------------------------------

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

# ---------------------------------------------------------------------------
# DynamoDB: orders table
# ---------------------------------------------------------------------------

resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }

  point_in_time_recovery {
    enabled = true
  }
}

# ---------------------------------------------------------------------------
# S3: private order-receipts bucket
# ---------------------------------------------------------------------------

resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_public_access_block" "order_receipts" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# ---------------------------------------------------------------------------
# CloudWatch log groups (14-day retention)
# ---------------------------------------------------------------------------

resource "aws_cloudwatch_log_group" "order_post" {
  name              = "/aws/lambda/order-post"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "order_consumer" {
  name              = "/aws/lambda/order-consumer"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "order_get" {
  name              = "/aws/lambda/order-get"
  retention_in_days = 14
}

# ---------------------------------------------------------------------------
# IAM: post handler role
# ---------------------------------------------------------------------------

resource "aws_iam_role" "order_post" {
  name = "order-post-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "order_post" {
  name = "order-post-policy"
  role = aws_iam_role.order_post.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["sqs:SendMessage"]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.order_post.arn}:*"
      }
    ]
  })
}

# ---------------------------------------------------------------------------
# IAM: consumer role
# ---------------------------------------------------------------------------

resource "aws_iam_role" "order_consumer" {
  name = "order-consumer-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "order_consumer" {
  name = "order-consumer-policy"
  role = aws_iam_role.order_consumer.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"]
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.order_consumer.arn}:*"
      }
    ]
  })
}

# ---------------------------------------------------------------------------
# IAM: get handler role
# ---------------------------------------------------------------------------

resource "aws_iam_role" "order_get" {
  name = "order-get-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "order_get" {
  name = "order-get-policy"
  role = aws_iam_role.order_get.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["dynamodb:GetItem"]
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.order_get.arn}:*"
      }
    ]
  })
}

# ---------------------------------------------------------------------------
# Lambda functions
# ---------------------------------------------------------------------------

resource "aws_lambda_function" "order_post" {
  function_name    = "order-post"
  role             = aws_iam_role.order_post.arn
  handler          = "handler_post.lambda_handler"
  runtime          = "python3.12"
  filename         = data.archive_file.order_post.output_path
  source_code_hash = data.archive_file.order_post.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  logging_config {
    log_format = "Text"
    log_group  = aws_cloudwatch_log_group.order_post.name
  }

  depends_on = [aws_cloudwatch_log_group.order_post]
}

resource "aws_lambda_function" "order_consumer" {
  function_name    = "order-consumer"
  role             = aws_iam_role.order_consumer.arn
  handler          = "handler_consumer.lambda_handler"
  runtime          = "python3.12"
  filename         = data.archive_file.order_consumer.output_path
  source_code_hash = data.archive_file.order_consumer.output_base64sha256
  timeout          = 30

  environment {
    variables = {
      ORDERS_TABLE    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.order_receipts.id
    }
  }

  logging_config {
    log_format = "Text"
    log_group  = aws_cloudwatch_log_group.order_consumer.name
  }

  depends_on = [aws_cloudwatch_log_group.order_consumer]
}

resource "aws_lambda_function" "order_get" {
  function_name    = "order-get"
  role             = aws_iam_role.order_get.arn
  handler          = "handler_get.lambda_handler"
  runtime          = "python3.12"
  filename         = data.archive_file.order_get.output_path
  source_code_hash = data.archive_file.order_get.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      ORDERS_TABLE = aws_dynamodb_table.orders.name
    }
  }

  logging_config {
    log_format = "Text"
    log_group  = aws_cloudwatch_log_group.order_get.name
  }

  depends_on = [aws_cloudwatch_log_group.order_get]
}

# ---------------------------------------------------------------------------
# SQS -> consumer event source mapping
# ---------------------------------------------------------------------------

resource "aws_lambda_event_source_mapping" "order_consumer" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.order_consumer.arn
  batch_size       = 10
}

# ---------------------------------------------------------------------------
# API Gateway REST API
# ---------------------------------------------------------------------------

resource "aws_api_gateway_rest_api" "orders" {
  name = "orders-api"

  endpoint_configuration {
    types = ["REGIONAL"]
  }
}

resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders.id
  parent_id   = aws_api_gateway_rest_api.orders.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "order_id" {
  rest_api_id = aws_api_gateway_rest_api.orders.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

# POST /orders
resource "aws_api_gateway_method" "orders_post" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "orders_post" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.orders_post.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.order_post.invoke_arn
}

# GET /orders/{id}
resource "aws_api_gateway_method" "order_get" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "order_get" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.order_id.id
  http_method             = aws_api_gateway_method.order_get.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.order_get.invoke_arn
}

resource "aws_api_gateway_deployment" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders.id

  triggers = {
    redeployment = sha1(jsonencode([
      aws_api_gateway_resource.orders.id,
      aws_api_gateway_resource.order_id.id,
      aws_api_gateway_method.orders_post.id,
      aws_api_gateway_method.order_get.id,
      aws_api_gateway_integration.orders_post.id,
      aws_api_gateway_integration.order_get.id,
    ]))
  }

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "orders" {
  deployment_id = aws_api_gateway_deployment.orders.id
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  stage_name    = "prod"
}

# ---------------------------------------------------------------------------
# API Gateway -> Lambda invoke permissions
# ---------------------------------------------------------------------------

resource "aws_lambda_permission" "order_post" {
  statement_id  = "AllowAPIGatewayInvokePost"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.order_post.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/*"
}

resource "aws_lambda_permission" "order_get" {
  statement_id  = "AllowAPIGatewayInvokeGet"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.order_get.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/*"
}
