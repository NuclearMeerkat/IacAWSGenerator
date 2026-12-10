data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

# --- create-order role -------------------------------------------------------

resource "aws_iam_role" "create_order" {
  name               = "${local.create_order_fn}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "create_order" {
  statement {
    actions   = ["sqs:SendMessage"]
    resources = [aws_sqs_queue.orders.arn]
  }
}

resource "aws_iam_role_policy" "create_order" {
  name   = "${local.create_order_fn}-policy"
  role   = aws_iam_role.create_order.id
  policy = data.aws_iam_policy_document.create_order.json
}

# --- order-consumer role -----------------------------------------------------

resource "aws_iam_role" "order_consumer" {
  name               = "${local.order_consumer_fn}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "order_consumer" {
  statement {
    actions = [
      "sqs:ReceiveMessage",
      "sqs:DeleteMessage",
      "sqs:GetQueueAttributes",
    ]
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
  name   = "${local.order_consumer_fn}-policy"
  role   = aws_iam_role.order_consumer.id
  policy = data.aws_iam_policy_document.order_consumer.json
}

# --- get-order role ----------------------------------------------------------

resource "aws_iam_role" "get_order" {
  name               = "${local.get_order_fn}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "get_order" {
  statement {
    actions   = ["dynamodb:GetItem"]
    resources = [aws_dynamodb_table.orders.arn]
  }
}

resource "aws_iam_role_policy" "get_order" {
  name   = "${local.get_order_fn}-policy"
  role   = aws_iam_role.get_order.id
  policy = data.aws_iam_policy_document.get_order.json
}
