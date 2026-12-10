resource "aws_sqs_queue" "orders_dlq" {
  name = local.orders_dlq_name

  sqs_managed_sse_enabled = true

  tags = {
    Name = local.orders_dlq_name
  }
}

resource "aws_sqs_queue" "orders" {
  name = local.orders_queue_name

  sqs_managed_sse_enabled = true

  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.orders_dlq.arn
    maxReceiveCount     = 3
  })

  tags = {
    Name = local.orders_queue_name
  }
}
