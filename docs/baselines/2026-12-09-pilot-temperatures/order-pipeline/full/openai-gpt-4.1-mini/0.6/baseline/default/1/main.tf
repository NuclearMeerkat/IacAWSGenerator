terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
  required_version = ">= 1.0.0"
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

resource "aws_lambda_function" "post_orders" {
  filename         = "post_orders.zip"
  function_name    = "post_orders"
  role             = aws_iam_role.lambda_post_orders.arn
  handler          = "post_orders.handler"
  runtime          = "python3.12"
  source_code_hash = data.archive_file.post_orders.output_base64sha256
}

resource "aws_lambda_function" "process_orders" {
  filename         = "process_orders.zip"
  function_name    = "process_orders"
  role             = aws_iam_role.lambda_process_orders.arn
  handler          = "process_orders.handler"
  runtime          = "python3.12"
  source_code_hash = data.archive_file.process_orders.output_base64sha256
}

resource "aws_lambda_event_source_mapping" "orders_queue" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.process_orders.arn
  batch_size       = 10
}

resource "aws_lambda_function" "get_orders" {
  filename         = "get_orders.zip"
  function_name    = "get_orders"
  role             = aws_iam_role.lambda_get_orders.arn
  handler          = "get_orders.handler"
  runtime          = "python3.12"
  source_code_hash = data.archive_file.get_orders.output_base64sha256
}

resource "aws_iam_role" "lambda_post_orders" {
  name = "lambda_post_orders"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_role" "lambda_process_orders" {
  name = "lambda_process_orders"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_role" "lambda_get_orders" {
  name = "lambda_get_orders"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [{
      Action    = "sts:AssumeRole",
      Effect    = "Allow",
      Principal = { Service = "lambda.amazonaws.com" }
    }]
  })
}

resource "aws_iam_role_policy" "lambda_post_orders_policy" {
  name = "lambda_post_orders_policy"
  role = aws_iam_role.lambda_post_orders.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["sqs:SendMessage"],
        Resource = aws_sqs_queue.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/post_orders:*"
      }
    ]
  })
}

resource "aws_iam_role_policy" "lambda_process_orders_policy" {
  name = "lambda_process_orders_policy"
  role = aws_iam_role.lambda_process_orders.id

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
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/process_orders:*"
      }
    ]
  })
}

resource "aws_iam_role_policy" "lambda_get_orders_policy" {
  name = "lambda_get_orders_policy"
  role = aws_iam_role.lambda_get_orders.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["dynamodb:GetItem"],
        Resource = aws_dynamodb_table.orders.arn
      },
      {
        Effect   = "Allow",
        Action   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"],
        Resource = "arn:aws:logs:*:*:log-group:/aws/lambda/get_orders:*"
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "post_orders" {
  name              = "/aws/lambda/post_orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "process_orders" {
  name              = "/aws/lambda/process_orders"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_orders" {
  name              = "/aws/lambda/get_orders"
  retention_in_days = 14
}

resource "aws_api_gateway_rest_api" "orders" {
  name = "orders-api"
}

resource "aws_api_gateway_resource" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders.id
  parent_id   = aws_api_gateway_rest_api.orders.root_resource_id
  path_part   = "orders"
}

resource "aws_api_gateway_resource" "orders_id" {
  rest_api_id = aws_api_gateway_rest_api.orders.id
  parent_id   = aws_api_gateway_resource.orders.id
  path_part   = "{id}"
}

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "get_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.orders_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_lambda_permission" "apigw_post_orders" {
  statement_id  = "AllowAPIGatewayInvokePost"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "apigw_get_orders" {
  statement_id  = "AllowAPIGatewayInvokeGet"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/GET/orders/*"
}

resource "aws_api_gateway_integration" "post_orders" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders.invoke_arn
}

resource "aws_api_gateway_integration" "get_orders" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.orders_id.id
  http_method             = aws_api_gateway_method.get_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders.invoke_arn
}

resource "aws_api_gateway_deployment" "orders" {
  depends_on = [
    aws_api_gateway_integration.post_orders,
    aws_api_gateway_integration.get_orders
  ]
  rest_api_id = aws_api_gateway_rest_api.orders.id
}

data "archive_file" "post_orders" {
  type        = "zip"
  source_dir  = "./post_orders"
  output_path = "post_orders.zip"
}

data "archive_file" "process_orders" {
  type        = "zip"
  source_dir  = "./process_orders"
  output_path = "process_orders.zip"
}

data "archive_file" "get_orders" {
  type        = "zip"
  source_dir  = "./get_orders"
  output_path = "get_orders.zip"
}
