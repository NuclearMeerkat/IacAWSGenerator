terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.2.0"
    }
    local = {
      source  = "hashicorp/local"
      version = ">= 2.4.0"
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

# DynamoDB orders table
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

# S3 bucket for order receipts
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

# IAM Role and Policy for POST /orders Lambda (send message to SQS)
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
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/post-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "post_orders_lambda_attach" {
  role       = aws_iam_role.post_orders_lambda_role.name
  policy_arn = aws_iam_policy.post_orders_lambda_policy.arn
}

# IAM Role and Policy for consumer Lambda (read from SQS, write to DynamoDB and S3)
resource "aws_iam_role" "consumer_lambda_role" {
  name = "consumer-lambda-role"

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
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/consumer-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "consumer_lambda_attach" {
  role       = aws_iam_role.consumer_lambda_role.name
  policy_arn = aws_iam_policy.consumer_lambda_policy.arn
}

# IAM Role and Policy for GET /orders/{id} Lambda (read from DynamoDB)
resource "aws_iam_role" "get_orders_lambda_role" {
  name = "get-orders-lambda-role"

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
        Resource = "arn:aws:logs:eu-central-1:*:log-group:/aws/lambda/get-orders-lambda:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "get_orders_lambda_attach" {
  role       = aws_iam_role.get_orders_lambda_role.name
  policy_arn = aws_iam_policy.get_orders_lambda_policy.arn
}

# Lambda function source code files and archive data (inline source here for example)
# POST /orders Lambda
resource "local_file" "post_orders_handler" {
  filename = "post_orders_handler.py"
  content  = <<EOF
import json
import boto3
import os

sqs = boto3.client('sqs')
queue_url = os.environ['QUEUE_URL']

def lambda_handler(event, context):
    body = json.loads(event['body'])
    message = json.dumps(body)
    sqs.send_message(QueueUrl=queue_url, MessageBody=message)
    return {
        'statusCode': 200,
        'body': json.dumps({'message': 'Order received'})
    }
EOF
}

data "archive_file" "post_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.post_orders_handler.filename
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
      QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  tags = {
    Name = "post-orders-lambda"
  }
}

resource "aws_cloudwatch_log_group" "post_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.post_orders_lambda.function_name}"
  retention_in_days = 14
}

# Consumer Lambda
resource "local_file" "consumer_handler" {
  filename = "consumer_handler.py"
  content  = <<EOF
import json
import boto3
import os

sqs = boto3.client('sqs')
dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')

queue_url = os.environ['QUEUE_URL']
table_name = os.environ['TABLE_NAME']
bucket_name = os.environ['BUCKET_NAME']

table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    for record in event['Records']:
        body = json.loads(record['body'])
        order_id = body['orderId']
        # Write to DynamoDB
        table.put_item(Item=body)
        # Store JSON receipt
        s3.put_object(Bucket=bucket_name, Key=f"{order_id}.json", Body=json.dumps(body), ContentType='application/json')
EOF
}

data "archive_file" "consumer_lambda_zip" {
  type        = "zip"
  source_file = local_file.consumer_handler.filename
  output_path = "consumer_lambda.zip"
}

resource "aws_lambda_function" "consumer_lambda" {
  function_name = "consumer-lambda"
  role          = aws_iam_role.consumer_lambda_role.arn
  handler       = "consumer_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.consumer_lambda_zip.output_path
  source_code_hash = data.archive_file.consumer_lambda_zip.output_base64sha256

  environment {
    variables = {
      QUEUE_URL   = aws_sqs_queue.orders.id
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.order_receipts.bucket
    }
  }

  tags = {
    Name = "consumer-lambda"
  }
}

resource "aws_cloudwatch_log_group" "consumer_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.consumer_lambda.function_name}"
  retention_in_days = 14
}

# Event source mapping for consumer Lambda from SQS
resource "aws_lambda_event_source_mapping" "consumer_sqs_mapping" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consumer_lambda.arn
  batch_size       = 10
  enabled          = true
}

# GET /orders/{id} Lambda
resource "local_file" "get_orders_handler" {
  filename = "get_orders_handler.py"
  content  = <<EOF
import json
import boto3
import os

dynamodb = boto3.resource('dynamodb')
table_name = os.environ['TABLE_NAME']
table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    order_id = event['pathParameters']['id']
    response = table.get_item(Key={'orderId': order_id})
    item = response.get('Item')
    if not item:
        return { 'statusCode': 404, 'body': json.dumps({'error': 'Order not found'}) }
    return { 'statusCode': 200, 'body': json.dumps(item) }
EOF
}

data "archive_file" "get_orders_lambda_zip" {
  type        = "zip"
  source_file = local_file.get_orders_handler.filename
  output_path = "get_orders_lambda.zip"
}

resource "aws_lambda_function" "get_orders_lambda" {
  function_name = "get-orders-lambda"
  role          = aws_iam_role.get_orders_lambda_role.arn
  handler       = "get_orders_handler.lambda_handler"
  runtime       = "python3.12"

  filename         = data.archive_file.get_orders_lambda_zip.output_path
  source_code_hash = data.archive_file.get_orders_lambda_zip.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  tags = {
    Name = "get-orders-lambda"
  }
}

resource "aws_cloudwatch_log_group" "get_orders_lambda_log_group" {
  name              = "/aws/lambda/${aws_lambda_function.get_orders_lambda.function_name}"
  retention_in_days = 14
}

# API Gateway REST API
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

# Integration POST /orders
resource "aws_api_gateway_integration" "post_orders_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_resource.id
  http_method             = aws_api_gateway_method.post_orders_method.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.post_orders_lambda.invoke_arn
}

# Permission for API Gateway to invoke POST Lambda
resource "aws_lambda_permission" "post_orders_api_permission" {
  statement_id  = "AllowAPIGatewayInvokePostOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.post_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/POST/orders"
}

# Method GET /orders/{id}
resource "aws_api_gateway_method" "get_orders_id_method" {
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  resource_id   = aws_api_gateway_resource.orders_id_resource.id
  http_method   = "GET"
  authorization = "NONE"
  request_parameters = {
    "method.request.path.id" = true
  }
}

# Integration GET /orders/{id}
resource "aws_api_gateway_integration" "get_orders_id_integration" {
  rest_api_id             = aws_api_gateway_rest_api.orders_api.id
  resource_id             = aws_api_gateway_resource.orders_id_resource.id
  http_method             = aws_api_gateway_method.get_orders_id_method.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.get_orders_lambda.invoke_arn
  request_parameters = {
    "integration.request.path.id" = "method.request.path.id"
  }
}

# Permission for API Gateway to invoke GET Lambda
resource "aws_lambda_permission" "get_orders_api_permission" {
  statement_id  = "AllowAPIGatewayInvokeGetOrders"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.get_orders_lambda.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.orders_api.execution_arn}/*/GET/orders/*"
}

# Deployment and prod stage
resource "aws_api_gateway_deployment" "orders_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.post_orders_integration,
    aws_api_gateway_integration.get_orders_id_integration
  ]
  rest_api_id = aws_api_gateway_rest_api.orders_api.id
}

resource "aws_api_gateway_stage" "prod" {
  stage_name    = "prod"
  rest_api_id   = aws_api_gateway_rest_api.orders_api.id
  deployment_id = aws_api_gateway_deployment.orders_api_deployment.id
}
