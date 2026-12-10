resource "aws_sqs_queue" "orders_dlq" {
  name = "orders-dlq"

  tags = {
    Name = "orders-dlq"
  }
}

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
