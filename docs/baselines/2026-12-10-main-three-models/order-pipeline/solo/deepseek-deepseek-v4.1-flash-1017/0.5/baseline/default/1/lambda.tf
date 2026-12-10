data "archive_file" "create_order" {
  type        = "zip"
  source_file = "${path.module}/lambda/create_order/handler.py"
  output_path = "${path.module}/build/create_order.zip"
}

data "archive_file" "consume_order" {
  type        = "zip"
  source_file = "${path.module}/lambda/consume_order/handler.py"
  output_path = "${path.module}/build/consume_order.zip"
}

data "archive_file" "get_order" {
  type        = "zip"
  source_file = "${path.module}/lambda/get_order/handler.py"
  output_path = "${path.module}/build/get_order.zip"
}

resource "aws_cloudwatch_log_group" "create_order" {
  name              = "/aws/lambda/order-create-order"
  retention_in_days = 14

  tags = {
    Name = "order-create-order-logs"
  }
}

resource "aws_cloudwatch_log_group" "consume_order" {
  name              = "/aws/lambda/order-consume-order"
  retention_in_days = 14

  tags = {
    Name = "order-consume-order-logs"
  }
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/order-get-order"
  retention_in_days = 14

  tags = {
    Name = "order-get-order-logs"
  }
}

resource "aws_lambda_function" "create_order" {
  function_name    = "order-create-order"
  role             = aws_iam_role.create_order.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.create_order.output_path
  source_code_hash = data.archive_file.create_order.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      QUEUE_URL = aws_sqs_queue.orders.id
    }
  }

  depends_on = [aws_cloudwatch_log_group.create_order]

  tags = {
    Name = "order-create-order"
  }
}

resource "aws_lambda_function" "consume_order" {
  function_name    = "order-consume-order"
  role             = aws_iam_role.consume_order.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.consume_order.output_path
  source_code_hash = data.archive_file.consume_order.output_base64sha256
  timeout          = 30
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.orders.name
      BUCKET_NAME = aws_s3_bucket.receipts.bucket
    }
  }

  depends_on = [aws_cloudwatch_log_group.consume_order]

  tags = {
    Name = "order-consume-order"
  }
}

resource "aws_lambda_function" "get_order" {
  function_name    = "order-get-order"
  role             = aws_iam_role.get_order.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.get_order]

  tags = {
    Name = "order-get-order"
  }
}

resource "aws_lambda_event_source_mapping" "consume_order" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consume_order.arn
  batch_size       = 10
}
