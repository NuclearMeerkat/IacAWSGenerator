data "archive_file" "post_order" {
  type        = "zip"
  source_file = "${path.module}/src/post_order.py"
  output_path = "${path.module}/post_order.zip"
}

data "archive_file" "order_consumer" {
  type        = "zip"
  source_file = "${path.module}/src/order_consumer.py"
  output_path = "${path.module}/order_consumer.zip"
}

data "archive_file" "get_order" {
  type        = "zip"
  source_file = "${path.module}/src/get_order.py"
  output_path = "${path.module}/get_order.zip"
}

resource "aws_cloudwatch_log_group" "post_order" {
  name              = "/aws/lambda/post-order"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "order_consumer" {
  name              = "/aws/lambda/order-consumer"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/get-order"
  retention_in_days = 14
}

resource "aws_lambda_function" "post_order" {
  function_name    = "post-order"
  role             = aws_iam_role.post_order.arn
  runtime          = "python3.12"
  handler          = "post_order.handler"
  filename         = data.archive_file.post_order.output_path
  source_code_hash = data.archive_file.post_order.output_base64sha256
  memory_size      = 256
  timeout          = 10

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  depends_on = [aws_cloudwatch_log_group.post_order]
}

resource "aws_lambda_function" "order_consumer" {
  function_name    = "order-consumer"
  role             = aws_iam_role.order_consumer.arn
  runtime          = "python3.12"
  handler          = "order_consumer.handler"
  filename         = data.archive_file.order_consumer.output_path
  source_code_hash = data.archive_file.order_consumer.output_base64sha256
  memory_size      = 256
  timeout          = 30

  environment {
    variables = {
      ORDERS_TABLE    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.receipts.bucket
    }
  }

  depends_on = [aws_cloudwatch_log_group.order_consumer]
}

resource "aws_lambda_function" "get_order" {
  function_name    = "get-order"
  role             = aws_iam_role.get_order.arn
  runtime          = "python3.12"
  handler          = "get_order.handler"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256
  memory_size      = 256
  timeout          = 10

  environment {
    variables = {
      ORDERS_TABLE = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.get_order]
}
