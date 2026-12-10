data "archive_file" "upload" {
  type        = "zip"
  source_file = "${path.module}/upload.py"
  output_path = "${path.module}/build/upload.zip"
}

data "archive_file" "browse" {
  type        = "zip"
  source_file = "${path.module}/browse.py"
  output_path = "${path.module}/build/browse.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/like.py"
  output_path = "${path.module}/build/like.zip"
}

resource "aws_cloudwatch_log_group" "upload" {
  name              = "/aws/lambda/${local.name_prefix}-upload-url"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "browse" {
  name              = "/aws/lambda/${local.name_prefix}-browse"
  retention_in_days = 14
}

resource "aws_cloudwatch_log_group" "like" {
  name              = "/aws/lambda/${local.name_prefix}-like"
  retention_in_days = 14
}

resource "aws_lambda_function" "upload" {
  function_name    = "${local.name_prefix}-upload-url"
  role             = aws_iam_role.upload.arn
  runtime          = "python3.12"
  handler          = "upload.handler"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256
  timeout          = 10
  memory_size      = 128

  environment {
    variables = {
      PHOTOS_TABLE               = aws_dynamodb_table.photos.name
      PHOTO_BUCKET               = aws_s3_bucket.photos.id
      UPLOAD_URL_EXPIRES_SECONDS = "300"
    }
  }

  depends_on = [aws_cloudwatch_log_group.upload]
}

resource "aws_lambda_function" "browse" {
  function_name    = "${local.name_prefix}-browse"
  role             = aws_iam_role.browse.arn
  runtime          = "python3.12"
  handler          = "browse.handler"
  filename         = data.archive_file.browse.output_path
  source_code_hash = data.archive_file.browse.output_base64sha256
  timeout          = 10
  memory_size      = 128

  environment {
    variables = {
      PHOTOS_TABLE      = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
      MAX_ITEMS         = "50"
    }
  }

  depends_on = [aws_cloudwatch_log_group.browse]
}

resource "aws_lambda_function" "like" {
  function_name    = "${local.name_prefix}-like"
  role             = aws_iam_role.like.arn
  runtime          = "python3.12"
  handler          = "like.handler"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 10
  memory_size      = 128

  environment {
    variables = {
      LIKES_TABLE = aws_dynamodb_table.likes.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like]
}

resource "aws_lambda_permission" "upload" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.this.execution_arn}/*/*"
}

resource "aws_lambda_permission" "browse" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.this.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.this.execution_arn}/*/*"
}
