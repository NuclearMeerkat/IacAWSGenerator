data "archive_file" "create_order" {
  type        = "zip"
  source_file = "${path.module}/src/create_order.py"
  output_path = "${path.module}/build/create_order.zip"
}

data "archive_file" "process_order" {
  type        = "zip"
  source_file = "${path.module}/src/process_order.py"
  output_path = "${path.module}/build/process_order.zip"
}

data "archive_file" "get_order" {
  type        = "zip"
  source_file = "${path.module}/src/get_order.py"
  output_path = "${path.module}/build/get_order.zip"
}

resource "aws_cloudwatch_log_group" "create_order" {
  name              = "/aws/lambda/create-order"
  retention_in_days = 14

  tags = {
    Name = "create-order-logs"
  }
}

resource "aws_cloudwatch_log_group" "process_order" {
  name              = "/aws/lambda/process-order"
  retention_in_days = 14

  tags = {
    Name = "process-order-logs"
  }
}

resource "aws_cloudwatch_log_group" "get_order" {
  name              = "/aws/lambda/get-order"
  retention_in_days = 14

  tags = {
    Name = "get-order-logs"
  }
}

resource "aws_lambda_function" "create_order" {
  function_name    = "create-order"
  role             = aws_iam_role.create_order.arn
  runtime          = "python3.12"
  handler          = "create_order.handler"
  filename         = data.archive_file.create_order.output_path
  source_code_hash = data.archive_file.create_order.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  depends_on = [aws_cloudwatch_log_group.create_order]

  tags = {
    Name = "create-order"
  }
}

resource "aws_lambda_function" "process_order" {
  function_name    = "process-order"
  role             = aws_iam_role.process_order.arn
  runtime          = "python3.12"
  handler          = "process_order.handler"
  filename         = data.archive_file.process_order.output_path
  source_code_hash = data.archive_file.process_order.output_base64sha256
  timeout          = 30
  memory_size      = 256

  environment {
    variables = {
      ORDERS_TABLE    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.order_receipts.bucket
    }
  }

  depends_on = [aws_cloudwatch_log_group.process_order]

  tags = {
    Name = "process-order"
  }
}

resource "aws_lambda_function" "get_order" {
  function_name    = "get-order"
  role             = aws_iam_role.get_order.arn
  runtime          = "python3.12"
  handler          = "get_order.handler"
  filename         = data.archive_file.get_order.output_path
  source_code_hash = data.archive_file.get_order.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      ORDERS_TABLE = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.get_order]

  tags = {
    Name = "get-order"
  }
}

resource "aws_lambda_event_source_mapping" "process_order" {
  event_source_arn        = aws_sqs_queue.orders.arn
  function_name           = aws_lambda_function.process_order.arn
  batch_size              = 10
  function_response_types = ["ReportBatchItemFailures"]
}
