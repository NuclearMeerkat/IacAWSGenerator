data "archive_file" "create_order" {
  type        = "zip"
  source_file = "${path.module}/handler_create_order.py"
  output_path = "${path.module}/handler_create_order.zip"
}

data "archive_file" "order_consumer" {
  type        = "zip"
  source_file = "${path.module}/handler_consume_order.py"
  output_path = "${path.module}/handler_consume_order.zip"
}

data "archive_file" "get_order" {
  type        = "zip"
  source_file = "${path.module}/handler_get_order.py"
  output_path = "${path.module}/handler_get_order.zip"
}

# --- log groups --------------------------------------------------------------

resource "aws_cloudwatch_log_group" "create_order" {
  name              = "/aws/lambda/${local.create_order_fn}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "order_consumer" {
  name              = "/aws/lambda/${local.order_consumer_fn}"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/${local.get_order_fn}"
  retention_in_days = 14
}

# --- functions ---------------------------------------------------------------

resource "aws_lambda_function" "create_order" {
  function_name    = local.create_order_fn
  role             = aws_iam_role.create_order.arn
  runtime          = "python3.12"
  handler          = "handler_create_order.handler"
  filename         = data.archive_file.create_order.output_path
  source_code_hash = data.archive_file.create_order.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.create_order]
}

resource "aws_lambda_function" "order_consumer" {
  function_name    = local.order_consumer_fn
  role             = aws_iam_role.order_consumer.arn
  runtime          = "python3.12"
  handler          = "handler_consume_order.handler"
  filename         = data.archive_file.order_consumer.output_path
  source_code_hash = data.archive_file.order_consumer.output_base64sha256
  timeout          = 30

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.receipts.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.order_consumer]
}

resource "aws_lambda_function" "get_order" {
  function_name    = local.get_order_fn
  role             = aws_iam_role.get_order.arn
  runtime          = "python3.12"
  handler          = "handler_get_order.handler"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.get_order]
}

resource "aws_lambda_event_source_mapping" "orders" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.order_consumer.arn
  batch_size       = 10
}
