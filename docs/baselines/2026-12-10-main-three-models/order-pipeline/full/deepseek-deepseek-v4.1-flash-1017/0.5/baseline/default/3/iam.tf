data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    sid     = "LambdaServiceAssumeRole"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

# --- POST /orders handler role: send messages to the orders queue only ---

resource "aws_iam_role" "post" {
  name               = "${local.post_function_name}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "${local.post_function_name}-role"
  }
}

data "aws_iam_policy_document" "post" {
  statement {
    sid       = "SendOrdersMessages"
    actions   = ["sqs:SendMessage"]
    resources = [aws_sqs_queue.orders.arn]
  }

  statement {
    sid       = "WriteFunctionLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.post.arn}:*"]
  }
}

resource "aws_iam_role_policy" "post" {
  name   = "order-post-policy"
  role   = aws_iam_role.post.id
  policy = data.aws_iam_policy_document.post.json
}

# --- SQS consumer role: consume the orders queue, write the table and receipts ---

resource "aws_iam_role" "consumer" {
  name               = "${local.consumer_function_name}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "${local.consumer_function_name}-role"
  }
}

data "aws_iam_policy_document" "consumer" {
  statement {
    sid = "ConsumeOrdersQueue"
    actions = [
      "sqs:ReceiveMessage",
      "sqs:DeleteMessage",
      "sqs:GetQueueAttributes",
    ]
    resources = [aws_sqs_queue.orders.arn]
  }

  statement {
    sid       = "WriteOrderItems"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.orders.arn]
  }

  statement {
    sid       = "WriteOrderReceipts"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.receipts.arn}/receipts/*"]
  }

  statement {
    sid       = "WriteFunctionLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.consumer.arn}:*"]
  }
}

resource "aws_iam_role_policy" "consumer" {
  name   = "order-consumer-policy"
  role   = aws_iam_role.consumer.id
  policy = data.aws_iam_policy_document.consumer.json
}

# --- GET /orders/{id} handler role: read a single item from the orders table ---

resource "aws_iam_role" "get" {
  name               = "${local.get_function_name}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "${local.get_function_name}-role"
  }
}

data "aws_iam_policy_document" "get" {
  statement {
    sid       = "ReadOrderItems"
    actions   = ["dynamodb:GetItem"]
    resources = [aws_dynamodb_table.orders.arn]
  }

  statement {
    sid       = "WriteFunctionLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.get.arn}:*"]
  }
}

resource "aws_iam_role_policy" "get" {
  name   = "order-get-policy"
  role   = aws_iam_role.get.id
  policy = data.aws_iam_policy_document.get.json
}
