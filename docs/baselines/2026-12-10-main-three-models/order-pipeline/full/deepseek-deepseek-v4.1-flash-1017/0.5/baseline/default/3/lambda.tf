data "archive_file" "post" {
  type        = "zip"
  source_file = "${path.module}/src/post_order.py"
  output_path = "${path.module}/build/post_order.zip"
}

data "archive_file" "consumer" {
  type        = "zip"
  source_file = "${path.module}/src/consume_order.py"
  output_path = "${path.module}/build/consume_order.zip"
}

data "archive_file" "get" {
  type        = "zip"
  source_file = "${path.module}/src/get_order.py"
  output_path = "${path.module}/build/get_order.zip"
}

resource "aws_lambda_function" "post" {
  function_name    = local.post_function_name
  description      = "Accepts POST /orders and enqueues the order"
  role             = aws_iam_role.post.arn
  runtime          = "python3.12"
  handler          = "post_order.handler"
  filename         = data.archive_file.post.output_path
  source_code_hash = data.archive_file.post.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.post]

  tags = {
    Name = local.post_function_name
  }
}

resource "aws_lambda_function" "consumer" {
  function_name    = local.consumer_function_name
  description      = "Consumes the orders queue and persists orders and receipts"
  role             = aws_iam_role.consumer.arn
  runtime          = "python3.12"
  handler          = "consume_order.handler"
  filename         = data.archive_file.consumer.output_path
  source_code_hash = data.archive_file.consumer.output_base64sha256
  timeout          = 30
  memory_size      = 256

  environment {
    variables = {
      ORDERS_TABLE_NAME    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET_NAME = aws_s3_bucket.receipts.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.consumer]

  tags = {
    Name = local.consumer_function_name
  }
}

resource "aws_lambda_function" "get" {
  function_name    = local.get_function_name
  description      = "Serves GET /orders/{id} from DynamoDB"
  role             = aws_iam_role.get.arn
  runtime          = "python3.12"
  handler          = "get_order.handler"
  filename         = data.archive_file.get.output_path
  source_code_hash = data.archive_file.get.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      ORDERS_TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.get]

  tags = {
    Name = local.get_function_name
  }
}

resource "aws_lambda_event_source_mapping" "orders" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consumer.arn
  batch_size       = 10
  enabled          = true
}
