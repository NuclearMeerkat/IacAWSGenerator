terraform {
  required_version = ">= 1.5.0"
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.4"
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

data "archive_file" "post_order" {
  type        = "zip"
  source_file = "${path.module}/post_order.py"
  output_path = "${path.module}/post_order.zip"
}

data "archive_file" "order_consumer" {
  type        = "zip"
  source_file = "${path.module}/order_consumer.py"
  output_path = "${path.module}/order_consumer.zip"
}

data "archive_file" "get_order" {
  type        = "zip"
  source_file = "${path.module}/get_order.py"
  output_path = "${path.module}/get_order.zip"
}

data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_cloudwatch_log_group" "post_order" {
  name              = "/aws/lambda/orders-post"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "order_consumer" {
  name              = "/aws/lambda/orders-consumer"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/orders-get"
  retention_in_days = 14
}

resource "aws_iam_role" "post_order" {
  name               = "orders-post-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role" "order_consumer" {
  name               = "orders-consumer-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role" "get_order" {
  name               = "orders-get-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "post_order" {
  statement {
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.post_order.arn}:*"]
  }
  statement {
    actions   = ["sqs:SendMessage"]
    resources = [aws_sqs_queue.orders.arn]
  }
}

resource "aws_iam_role_policy" "post_order" {
  name   = "orders-post-policy"
  role   = aws_iam_role.post_order.id
  policy = data.aws_iam_policy_document.post_order.json
}

data "aws_iam_policy_document" "order_consumer" {
  statement {
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.order_consumer.arn}:*"]
  }
  statement {
    actions   = ["sqs:ReceiveMessage", "sqs:DeleteMessage", "sqs:GetQueueAttributes"]
    resources = [aws_sqs_queue.orders.arn]
  }
  statement {
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.orders.arn]
  }
  statement {
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.receipts.arn}/*"]
  }
}

resource "aws_iam_role_policy" "order_consumer" {
  name   = "orders-consumer-policy"
  role   = aws_iam_role.order_consumer.id
  policy = data.aws_iam_policy_document.order_consumer.json
}

data "aws_iam_policy_document" "get_order" {
  statement {
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.get_order.arn}:*"]
  }
  statement {
    actions   = ["dynamodb:GetItem"]
    resources = [aws_dynamodb_table.orders.arn]
  }
}

resource "aws_iam_role_policy" "get_order" {
  name   = "orders-get-policy"
  role   = aws_iam_role.get_order.id
  policy = data.aws_iam_policy_document.get_order.json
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

resource "aws_s3_bucket" "receipts" {
  bucket = "order-receipts"
}

resource "aws_s3_bucket_public_access_block" "receipts" {
  bucket                  = aws_s3_bucket.receipts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "receipts" {
  bucket = aws_s3_bucket.receipts.id
  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_lambda_function" "post_order" {
  function_name    = "orders-post"
  role             = aws_iam_role.post_order.arn
  handler          = "post_order.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.post_order.output_path
  source_code_hash = data.archive_file.post_order.output_base64sha256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.post_order,
    aws_iam_role_policy.post_order
  ]
}

resource "aws_lambda_function" "order_consumer" {
  function_name    = "orders-consumer"
  role             = aws_iam_role.order_consumer.arn
  handler          = "order_consumer.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.order_consumer.output_path
  source_code_hash = data.archive_file.order_consumer.output_base64sha256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.receipts.bucket
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.order_consumer,
    aws_iam_role_policy.order_consumer
  ]
}

resource "aws_lambda_function" "get_order" {
  function_name    = "orders-get"
  role             = aws_iam_role.get_order.arn
  handler          = "get_order.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.get_order,
    aws_iam_role_policy.get_order
  ]
}

resource "aws_lambda_event_source_mapping" "order_consumer" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.order_consumer.arn
  batch_size       = 10
}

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

resource "aws_api_gateway_method" "post_orders" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.orders.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "post_orders" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.orders.id
  http_method             = aws_api_gateway_method.post_orders.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_order.invoke_arn
}

resource "aws_api_gateway_method" "get_order" {
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  resource_id   = aws_api_gateway_resource.order_id.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "get_order" {
  rest_api_id             = aws_api_gateway_rest_api.orders.id
  resource_id             = aws_api_gateway_resource.order_id.id
  http_method             = aws_api_gateway_method.get_order.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_order.invoke_arn
}

resource "aws_lambda_permission" "post_order" {
  statement_id  = "AllowAPIGatewayPostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_order.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/POST/orders"
}

resource "aws_lambda_permission" "get_order" {
  statement_id  = "AllowAPIGatewayGetOrder"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_order.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders.execution_arn}/*/GET/orders/*"
}

resource "aws_api_gateway_deployment" "orders" {
  rest_api_id = aws_api_gateway_rest_api.orders.id

  triggers = {
    redeployment = sha1(jsonencode([
      aws_api_gateway_resource.orders.id,
      aws_api_gateway_resource.order_id.id,
      aws_api_gateway_method.post_orders.id,
      aws_api_gateway_integration.post_orders.id,
      aws_api_gateway_method.get_order.id,
      aws_api_gateway_integration.get_order.id,
    ]))
  }

  depends_on = [
    aws_api_gateway_method.post_orders,
    aws_api_gateway_integration.post_orders,
    aws_api_gateway_method.get_order,
    aws_api_gateway_integration.get_order,
  ]
}

resource "aws_api_gateway_stage" "prod" {
  deployment_id = aws_api_gateway_deployment.orders.id
  rest_api_id   = aws_api_gateway_rest_api.orders.id
  stage_name    = "prod"
}
