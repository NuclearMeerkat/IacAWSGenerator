resource "aws_cloudwatch_log_group" "producer" {
  name              = "/aws/lambda/order-producer"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "consumer" {
  name              = "/aws/lambda/order-consumer"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "reader" {
  name              = "/aws/lambda/order-reader"
  retention_in_days = 14
}

data "archive_file" "producer" {
  type        = "zip"
  source_file = "${path.module}/handlers/producer.py"
  output_path = "${path.module}/build/producer.zip"
}

data "archive_file" "consumer" {
  type        = "zip"
  source_file = "${path.module}/handlers/consumer.py"
  output_path = "${path.module}/build/consumer.zip"
}

data "archive_file" "reader" {
  type        = "zip"
  source_file = "${path.module}/handlers/reader.py"
  output_path = "${path.module}/build/reader.zip"
}

resource "aws_lambda_function" "producer" {
  function_name    = "order-producer"
  role             = aws_iam_role.producer.arn
  handler          = "producer.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.producer.output_path
  source_code_hash = data.archive_file.producer.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      ORDERS_QUEUE_URL = aws_sqs_queue.orders.url
    }
  }

  depends_on = [aws_cloudwatch_log_group.producer]
}

resource "aws_lambda_function" "consumer" {
  function_name    = "order-consumer"
  role             = aws_iam_role.consumer.arn
  handler          = "consumer.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.consumer.output_path
  source_code_hash = data.archive_file.consumer.output_base64sha256
  timeout          = 30

  environment {
    variables = {
      ORDERS_TABLE    = aws_dynamodb_table.orders.name
      RECEIPTS_BUCKET = aws_s3_bucket.receipts.bucket
    }
  }

  depends_on = [aws_cloudwatch_log_group.consumer]
}

resource "aws_lambda_function" "reader" {
  function_name    = "order-reader"
  role             = aws_iam_role.reader.arn
  handler          = "reader.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.reader.output_path
  source_code_hash = data.archive_file.reader.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      ORDERS_TABLE = aws_dynamodb_table.orders.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.reader]
}

resource "aws_lambda_event_source_mapping" "consumer" {
  event_source_arn = aws_sqs_queue.orders.arn
  function_name    = aws_lambda_function.consumer.arn
  batch_size       = 10
}
