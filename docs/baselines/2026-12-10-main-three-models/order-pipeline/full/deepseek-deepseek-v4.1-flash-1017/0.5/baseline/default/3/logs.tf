resource "aws_cloudwatch_log_group" "post" {
  name              = "/aws/lambda/${local.post_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.post_function_name}"
  }
}

resource "aws_cloudwatch_log_group" "consumer" {
  name              = "/aws/lambda/${local.consumer_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.consumer_function_name}"
  }
}

resource "aws_cloudwatch_log_group" "get" {
  name              = "/aws/lambda/${local.get_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.get_function_name}"
  }
}
