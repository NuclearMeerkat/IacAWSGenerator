terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.3.0"
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

locals {
  lambda_log_retention_days = 14
}

// SQS dead-letter queue
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
}

// SQS main queue with DLQ configured for 3 maxReceiveCount
resource "aws_sqs_queue" "orders" {
  name       = "orders"
  fifo_queue = false
  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })
}

// DynamoDB Orders table
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }
}

// Private S3 bucket for receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

// IAM Role and policy for POST /orders Lambda (enqueue messages)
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

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"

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
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/post-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

// IAM Role and policy for consumer Lambda (SQS to DynamoDB + S3)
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

resource "aws_iam_policy" "consumer_lambda_policy" {
  name = "consumer-lambda-policy"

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
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.order_receipts.arn}/*"
      },
      {
        Effect   = "Allow"
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/consumer-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "consumer_lambda_attach" {
  role       = aws_iam_role.consumer_lambda_role.name
  policy_arn = aws_iam_policy.consumer_lambda_policy.arn
}

// IAM Role and policy for GET Lambda (reads from DynamoDB)
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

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

resource "aws_iam_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"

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
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/get-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

// Define the POST /orders Lambda function
resource "aws_lambda_function" "post_orders" {
  function_name    = "post-orders-lambda"
  filename         = data.archive_file.post_orders_lambda_zip.output_path
  handler          = "handler.lambda_handler"
  runtime          = "python3.12"
  role             = aws_iam_role.post_orders_lambda_role.arn
  source_code_hash = data.archive_file.post_orders_lambda_zip.output_base64sha256
  publish          = true
}

// Define the consumer Lambda function
resource "aws_lambda_function" "consumer" {
  function_name    = "consumer-lambda"
  filename         = data.archive_file.consumer_lambda_zip.output_path
  handler          = "handler.lambda_handler"
  runtime          = "python3.12"
  role             = aws_iam_role.consumer_lambda_role.arn
  source_code_hash = data.archive_file.consumer_lambda_zip.output_base64sha256
  publish          = true
}

// Consumer Lambda event source mapping
resource "aws_lambda_event_source_mapping" "consumer_sqs" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consumer.arn
  batch_size       = 10
  enabled          = true
}

// Define the GET /orders/{id} Lambda function
resource "aws_lambda_function" "get_orders" {
  function_name    = "get-orders-lambda"
  filename         = data.archive_file.get_orders_lambda_zip.output_path
  handler          = "handler.lambda_handler"
  runtime          = "python3.12"
  role             = aws_iam_role.get_orders_lambda_role.arn
  source_code_hash = data.archive_file.get_orders_lambda_zip.output_base64sha256
  publish          = true
}

// API Gateway REST API
resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

// POST /orders resource
resource "aws_api_gateway_resource" "orders_post_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

// GET /orders resource
resource "aws_api_gateway_resource" "orders_get_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "order_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_get_resource.id
  path_part   = "{id}"
}

// POST method on /orders
resource "aws_api_gateway_method" "post_orders_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_post_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

// GET method on /orders/{id}
resource "aws_api_gateway_method" "get_order_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.order_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
}

// Lambda permission for POST
resource "aws_lambda_permission" "allow_apigw_post" {
  statement_id  = "AllowAPIGatewayInvokePost"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

// Lambda permission for GET
resource "aws_lambda_permission" "allow_apigw_get" {
  statement_id  = "AllowAPIGatewayInvokeGet"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

// Integration POST /orders
resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_post_resource.id
  http_method = aws_api_gateway_method.post_orders_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

// Integration GET /orders/{id}
resource "aws_api_gateway_integration" "get_order_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.order_id_resource.id
  http_method = aws_api_gateway_method.get_order_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

// Deploy API Gateway
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_order_integration,
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
}

// Log groups for each Lambda with 14-day retention
resource "aws_cloudwatch_log_group" "post_orders_log_group" {
  name              = "/aws/lambda/post-orders-lambda"
  retention_in_days = local.lambda_log_retention_days
}

resource "aws_cloudwatch_log_group" "consumer_log_group" {
  name              = "/aws/lambda/consumer-lambda"
  retention_in_days = local.lambda_log_retention_days
}

resource "aws_cloudwatch_log_group" "get_orders_log_group" {
  name              = "/aws/lambda/get-orders-lambda"
  retention_in_days = local.lambda_log_retention_days
}

// Data archives for Lambdas
// POST orders handler source
data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = "post_orders_handler.py"
  output_path = "post_orders_lambda.zip"
}

data "archive_file" "consumer_lambda_zip" {
  type        = "zip"
  source_file = "consumer_handler.py"
  output_path = "consumer_lambda.zip"
}

data "archive_file" "get_orders_lambda_zip" {
  type        = "zip"
  source_file = "get_orders_handler.py"
  output_path = "get_orders_lambda.zip"
}

variable "region" {
  type    = string
  default = "eu-central-1"
}
