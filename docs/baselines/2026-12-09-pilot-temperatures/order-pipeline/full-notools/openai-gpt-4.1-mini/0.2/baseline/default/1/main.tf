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

# SQS main queue with DLQ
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

# DynamoDB table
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

# Private S3 bucket for receipts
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

# IAM Roles and Policies for Lambdas

# POST /orders Lambda role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "post_orders_lambda_policy" {
  name = "post-orders-lambda-policy"
  role = aws_iam_role.post_orders_lambda_role.id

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

# POST /orders Lambda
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

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  tags = {
    Name = "post-orders-lambda"
  }
}

# POST /orders Lambda CloudWatch Log Group
resource "aws_cloudwatch_log_group" "post_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders_lambda.function_name}"
  retention_in_days = 14
}

# Consumer Lambda role
resource "aws_iam_role" "consumer_lambda_role" {
  name = "orders-consumer-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "consumer_lambda_policy" {
  name = "orders-consumer-lambda-policy"
  role = aws_iam_role.consumer_lambda_role.id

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

# Consumer Lambda
data "archive_file" "consumer_lambda_zip" {
  type        = "zip"
  source_file = "consumer_handler.py"
  output_path = "consumer_lambda.zip"
}

resource "aws_lambda_function" "consumer_lambda" {
  function_name = "orders-consumer-lambda"
  role          = aws_iam_role.consumer_lambda_role.arn
  handler       = "consumer_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.consumer_lambda_zip.output_path
  source_code_hash = data.archive_file.consumer_lambda_zip.output_base64sha256

  tags = {
    Name = "orders-consumer-lambda"
  }
}

# Event source mapping for consumer Lambda from SQS
resource "aws_lambda_event_source_mapping" "consumer_sqs_mapping" {
  event_source_arn       = aws_sqs_queue.orders.arn
  function_name          = aws_lambda_function.consumer_lambda.arn
  batch_size             = 10
  maximum_retry_attempts = 3
  enabled                = true
}

# Consumer Lambda CloudWatch Log Group
resource "aws_cloudwatch_log_group" "consumer_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.consumer_lambda.function_name}"
  retention_in_days = 14
}

# GET /orders/{id} Lambda role
resource "aws_iam_role" "get_order_lambda_role" {
  name = "get-order-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "get_order_lambda_policy" {
  name = "get-order-lambda-policy"
  role = aws_iam_role.get_order_lambda_role.id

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

# GET /orders/{id} Lambda
data "archive_file" "get_order_lambda_zip" {
  type        = "zip"
  source_file = "get_order_handler.py"
  output_path = "get_order_lambda.zip"
}

resource "aws_lambda_function" "get_order_lambda" {
  function_name = "get-order-lambda"
  role          = aws_iam_role.get_order_lambda_role.arn
  handler       = "get_order_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.get_order_lambda_zip.output_path
  source_code_hash = data.archive_file.get_order_lambda_zip.output_base64sha256

  tags = {
    Name = "get-order-lambda"
  }
}

# GET /orders/{id} Lambda CloudWatch Log Group
resource "aws_cloudwatch_log_group" "get_order_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_order_lambda.function_name}"
  retention_in_days = 14
}

# API Gateway REST API
resource "aws_api_gateway_rest_api" "orders_api" {
  name = "orders-api"
}

# API Gateway resource /orders
resource "aws_api_gateway_resource" "orders_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_rest_api.orders_api.root_resource_id
  path_part   = "orders"
}

# API Gateway resource /orders/{id}
resource "aws_api_gateway_resource" "order_id_resource" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  parent_id   = aws_api_gateway_resource.orders_resource.id
  path_part   = "{id}"
}

# POST /orders method
resource "aws_api_gateway_method" "post_orders_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_resource.id
  http_method   = "POST"
  authorization = "NONE"
}

# POST /orders integration with Lambda
resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.orders_resource.id
  http_method = aws_api_gateway_method.post_orders_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders_lambda.invoke_arn
}

# GET /orders/{id} method
resource "aws_api_gateway_method" "get_order_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.order_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
  request_parameters = {
    "method.request.path.id" = true
  }
}

# GET /orders/{id} integration with Lambda
resource "aws_api_gateway_integration" "get_order_integration" {
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  resource_id = aws_api_gateway_resource.order_id_resource.id
  http_method = aws_api_gateway_method.get_order_method.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_order_lambda.invoke_arn
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "post_orders_api_permission" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "get_order_api_permission" {
  statement_id  = "AllowAPIGatewayInvokeGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_order_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_order_integration
  ]

  rest_api_id = aws_api_gateway_rest_api.orders_api.id
  triggers = {
    redeployment = sha1(jsonencode([
      aws_api_gateway_method.post_orders_method.http_method,
      aws_api_gateway_method.get_order_method.http_method
    ]))
  }
}

resource "aws_api_gateway_stage" "orders_api_stage" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
  stage_name    = "prod"
}
