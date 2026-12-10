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
}

resource "aws_s3_bucket_acl" "order_receipts_acl" {
  bucket = aws_s3_bucket.order_receipts.id
  acl    = "private"
}

// IAM Role and Policy for POST /orders Lambda
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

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
}

resource "aws_iam_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:SendMessage"],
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

// IAM Role and Policy for SQS consumer Lambda
resource "aws_iam_role" "consumer_lambda_role" {
  name = "consumer-lambda-role"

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
}

resource "aws_iam_policy" "consumer_lambda_policy" {
  name = "consumer-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["dynamodb:PutItem"],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["s3:PutObject"],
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

resource "aws_iam_role_policy_attachment" "consumer_lambda_attach" {
  role       = aws_iam_role.consumer_lambda_role.name
  policy_arn = aws_iam_policy.consumer_lambda_policy.arn
}

// IAM Role and Policy for GET /orders/{id} Lambda
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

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
}

resource "aws_iam_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["dynamodb:GetItem"],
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

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

// Lambda function for POST /orders
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = "python3.12"
  handler       = "post_orders.handler"
  role          = aws_iam_role.post_orders_lambda_role.arn

  source_code_hash = data.archive_file.post_orders.output_base64sha256
  filename         = data.archive_file.post_orders.output_path

  environment {
    variables = {
      SQS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  tracing_config {
    mode = "PassThrough"
  }
}

// Lambda function for SQS consumer
resource "aws_lambda_function" "consumer" {
  function_name = "orders-consumer"
  runtime       = "python3.12"
  handler       = "consumer.handler"
  role          = aws_iam_role.consumer_lambda_role.arn

  source_code_hash = data.archive_file.consumer.output_base64sha256
  filename         = data.archive_file.consumer.output_path

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
      S3_BUCKET      = aws_s3_bucket.order_receipts.bucket
    }
  }

  tracing_config {
    mode = "PassThrough"
  }
}

resource "aws_lambda_event_source_mapping" "consumer_sqs" {
  event_source_arn                   = aws_sqs_queue.orders.arn
  function_name                      = aws_lambda_function.consumer.arn
  batch_size                         = 10
  enabled                            = true
  maximum_batching_window_in_seconds = 0
  depends_on                         = [aws_lambda_function.consumer]
}

// Lambda function for GET /orders/{id}
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  runtime       = "python3.12"
  handler       = "get_orders.handler"
  role          = aws_iam_role.get_orders_lambda_role.arn

  source_code_hash = data.archive_file.get_orders.output_base64sha256
  filename         = data.archive_file.get_orders.output_path

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.orders.name
    }
  }

  tracing_config {
    mode = "PassThrough"
  }
}

// CloudWatch Log Groups for each Lambda with 14-day retention
resource "aws_cloudwatch_log_group" "post_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consumer_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.consumer.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}

// API Gateway REST API
resource "aws_api_gateway_rest_api" "orders_api" {
  name        = "orders-api"
  description = "REST API for order backend"
}

// Resource /orders
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

// Resource /orders/{id}
resource "aws_api_gateway_resource" "orders_id" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

// Method POST /orders
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

// Integration POST /orders
resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders.id
  http_method = aws_api_gateway_method.post_orders.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

// Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

// Method GET /orders/{id}
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

// Integration GET /orders/{id}
resource "aws_api_gateway_integration" "get_orders_lambda" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_id.id
  http_method = aws_api_gateway_method.get_orders_id.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

// Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

// Deployment and stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_orders_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
}

resource "aws_api_gateway_stage" "prod" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
  stage_name    = "prod"
}

// Archive files for Lambdas

data "archive_file" "post_orders" {
  type        = "zip"
  source_dir  = "./post_orders"
  output_path = "post_orders.zip"
}

data "archive_file" "consumer" {
  type        = "zip"
  source_dir  = "./consumer"
  output_path = "consumer.zip"
}

data "archive_file" "get_orders" {
  type        = "zip"
  source_dir  = "./get_orders"
  output_path = "get_orders.zip"
}

variable "region" {
  default = "eu-central-1"
}
