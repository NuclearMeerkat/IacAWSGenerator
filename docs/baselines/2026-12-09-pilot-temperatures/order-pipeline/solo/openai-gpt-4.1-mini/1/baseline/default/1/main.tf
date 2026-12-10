terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.3.0"
    }
  }
  required_version = ">= 1.4"
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

// SQS queues
resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"
  tags = {
    Name = "orders-dlq"
  }
}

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

// DynamoDB table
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

// S3 bucket
resource "aws_s3_bucket" "order_receipts" {
  bucket = "order-receipts"

  tags = {
    Name = "order-receipts"
  }
}

resource "aws_s3_bucket_public_access_block" "order_receipts" {
  bucket                  = aws_s3_bucket.order_receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

// IAM roles and policies for Lambdas

// POST /orders Lambda role
resource "aws_iam_role" "post_orders_lambda_role" {
  name = "post-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "post_orders_send_sqs" {
  name        = "PostOrdersSendSqsPolicy"
  description = "Allow Lambda to send messages to the orders SQS queue"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect   = "Allow"
      Action   = ["sqs:SendMessage"]
      Resource = aws_sqs_queue.orders.arn
    }]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_send_sqs_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_send_sqs.arn
}

resource "aws_iam_policy_attachment" "post_orders_basic_execution" {
  name       = "post-orders-lambda-basic-execution"
  roles      = [aws_iam_role.post_orders_lambda_role.name]
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

// POST /orders Lambda
resource "aws_lambda_function" "post_orders" {
  function_name = "post-orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"
  role          = aws_iam_role.post_orders_lambda_role.arn

  filename         = data.archive_file.post_orders_lambda.output_path
  source_code_hash = data.archive_file.post_orders_lambda.output_base64sha256

  tags = {
    Name = "post-orders"
  }
}

data "archive_file" "post_orders_lambda" {
  type        = "zip"
  source_file = "post_orders/handler.py"
  output_path = "post_orders/post_orders.zip"
}

// Orders queue consumer Lambda role
resource "aws_iam_role" "consume_orders_lambda_role" {
  name = "consume-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "consume_orders_policy" {
  name        = "ConsumeOrdersLambdaPolicy"
  description = "Allow Lambda to consume SQS, write DynamoDB, and S3 putObject"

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
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "consume_orders_policy_attach" {
  role       = aws_iam_role.consume_orders_lambda_role.name
  policy_arn = aws_iam_policy.consume_orders_policy.arn
}

resource "aws_iam_policy_attachment" "consume_orders_basic_execution" {
  name       = "consume-orders-lambda-basic-execution"
  roles      = [aws_iam_role.consume_orders_lambda_role.name]
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

// Lambda function consuming orders queue
resource "aws_lambda_function" "consume_orders" {
  function_name = "consume-orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"
  role          = aws_iam_role.consume_orders_lambda_role.arn

  filename         = data.archive_file.consume_orders_lambda.output_path
  source_code_hash = data.archive_file.consume_orders_lambda.output_base64sha256

  tags = {
    Name = "consume-orders"
  }
}

data "archive_file" "consume_orders_lambda" {
  type        = "zip"
  source_file = "consume_orders/handler.py"
  output_path = "consume_orders/consume_orders.zip"
}

// Event source mapping for orders queue
resource "aws_lambda_event_source_mapping" "orders_queue_mapping" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consume_orders.arn
  batch_size       = 10
  enabled          = true
}

// GET /orders/{id} Lambda role
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect    = "Allow"
      Principal = { Service = "lambda.amazonaws.com" }
      Action    = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_policy" "get_orders_read_policy" {
  name        = "GetOrdersReadPolicy"
  description = "Allow Lambda to read the DynamoDB orders table"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect   = "Allow"
      Action   = ["dynamodb:GetItem"]
      Resource = aws_dynamodb_table.orders.arn
    }]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_read_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_read_policy.arn
}

resource "aws_iam_policy_attachment" "get_orders_basic_execution" {
  name       = "get-orders-lambda-basic-execution"
  roles      = [aws_iam_role.get_orders_lambda_role.name]
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

// GET /orders Lambda
resource "aws_lambda_function" "get_orders" {
  function_name = "get-orders"
  runtime       = "python3.12"
  handler       = "handler.lambda_handler"
  role          = aws_iam_role.get_orders_lambda_role.arn

  filename         = data.archive_file.get_orders_lambda.output_path
  source_code_hash = data.archive_file.get_orders_lambda.output_base64sha256

  tags = {
    Name = "get-orders"
  }
}

data "archive_file" "get_orders_lambda" {
  type        = "zip"
  source_file = "get_orders/handler.py"
  output_path = "get_orders/get_orders.zip"
}

// API Gateway REST API
resource "aws_api_gateway_rest_api" "order_api" {
  name = "order-api"
}

// API resource /orders
resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_rest_api.order_api.root_resource_id
  path_part   = "orders"
}

// API resource /orders/{id}
resource "aws_api_gateway_resource" "order_id" {
  rest_api_id = aws_api_gateway_rest_api.order_api.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

// Method POST /orders
resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.order_api.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

// Method GET /orders/{id}
resource "aws_api_gateway_method" "get_order_id" {
  rest_api_id   = aws_api_gateway_rest_api.order_api.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_order_lambda" {
  rest_api_id             = aws_api_gateway_rest_api.order_api.id
  resource_id             = aws_api_gateway_resource.order_id.id
  http_method             = aws_api_gateway_method.get_order_id.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

// Permissions for API Gateway to invoke Lambdas
resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.order_api.execution_arn}/*/GET/orders/*"
}

// Deployment and stage
resource "aws_api_gateway_deployment" "deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_lambda,
    aws_api_gateway_integration.get_order_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.order_api.id
  stage_name  = "prod"
}

// CloudWatch Log groups with 14 days retention for each Lambda
resource "aws_cloudwatch_log_group" "post_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consume_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.consume_orders.function_name}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders_logs" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders.function_name}"
  retention_in_days = 14
}
