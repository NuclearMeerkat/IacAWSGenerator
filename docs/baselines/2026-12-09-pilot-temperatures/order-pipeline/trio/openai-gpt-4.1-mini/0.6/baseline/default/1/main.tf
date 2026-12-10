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

# SQS Dead Letter Queue
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"

  tags = {
    Name = "orders-dlq"
  }
}

# SQS main queue with DLQ and maxReceiveCount 3
resource "aws_sqs_queue" "orders" {
  name = "orders"

  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })

  tags = {
    Name = "orders"
  }
}

# DynamoDB table orders
resource "aws_dynamodb_table" "orders" {
  name         = "orders"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "orderId"

  attribute {
    name = "orderId"
    type = "S"
  }

  tags = {
    Name = "orders"
  }
}

# Private S3 bucket order-receipts
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  acl = "private"

  tags = {
    Name = "order-receipts"
  }
}

resource "aws_s3_bucket_public_access_block" "order_receipts_block" {
  bucket = aws_s3_bucket.order_receipts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# IAM Role and Policy for POST /orders Lambda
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

resource "aws_iam_role_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  role = aws_iam_role.post_orders_lambda_role.id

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
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# IAM Role and Policy for consumer Lambda (reads SQS, writes DynamoDB and S3)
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

resource "aws_iam_role_policy" "consumer_lambda_policy" {
  name = "consumer-lambda-policy"
  role = aws_iam_role.consumer_lambda_role.id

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
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# IAM Role and Policy for GET /orders/{id} Lambda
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

resource "aws_iam_role_policy" "get_orders_lambda_policy" {
  name = "get-orders-lambda-policy"
  role = aws_iam_role.get_orders_lambda_role.id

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
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

# Lambda functions
# POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  filename      = "post_orders.zip"
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"
  role          = aws_iam_role.post_orders_lambda_role.arn

  source_code_hash = filebase64sha256("post_orders.zip")

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  tags = {
    Name = "post-orders"
  }
}

# Consumer Lambda (triggered by SQS)
resource "aws_lambda_function" "consumer" {
  function_name = "orders-consumer"
  filename      = "consumer.zip"
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"
  role          = aws_iam_role.consumer_lambda_role.arn

  source_code_hash = filebase64sha256("consumer.zip")

  environment {
    variables = {
      ORDERS_TABLE    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.order_receipts.bucket
    }
  }

  tags = {
    Name = "orders-consumer"
  }
}

resource "aws_lambda_event_source_mapping" "consumer_sqs" {
  event_source_arn       = aws_sqs_queue.orders.arn
  function_name          = aws_lambda_function.consumer.arn
  batch_size             = 10
  maximum_retry_attempts = 3
}

# GET /orders/{id} Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  filename      = "get_orders.zip"
  handler       = "handler.lambda_handler"
  runtime       = "python3.12"
  role          = aws_iam_role.get_orders_lambda_role.arn

  source_code_hash = filebase64sha256("get_orders.zip")

  environment {
    variables = {
      ORDERS_TABLE = aws_dynamodb_table.orders.name
    }
  }

  tags = {
    Name = "get-orders"
  }
}

# CloudWatch Log Groups for Lambdas with 14 days retention
resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consumer_logs" {
  name              = "/aws/lambda/${aws_lambda_function.consumer.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"

  endpoint_configuration {
    types = ["REGIONAL"]
  }

  tags = {
    Name = "orders-api"
  }
}

# API Gateway Resources
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "orders_id" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

# POST /orders method
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePost"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_orders_id" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_orders_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_id.id
  http_method             = aws_api_gateway_method.get_orders_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGet"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"

  source_arn = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deploy the API
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_orders_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  stage_name  = "prod"
}
