data "archive_file" "upload_url" {
  type        = "zip"
  source_file = "${path.module}/handlers/upload_url.py"
  output_path = "${path.module}/build/upload_url.zip"
}

data "archive_file" "list_photos" {
  type        = "zip"
  source_file = "${path.module}/handlers/list_photos.py"
  output_path = "${path.module}/build/list_photos.zip"
}

data "archive_file" "photo_detail" {
  type        = "zip"
  source_file = "${path.module}/handlers/photo_detail.py"
  output_path = "${path.module}/build/photo_detail.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/handlers/like.py"
  output_path = "${path.module}/build/like.zip"
}

resource "aws_cloudwatch_log_group" "lambda" {
  for_each = local.lambda_functions

  name              = "/aws/lambda/${each.value}"
  retention_in_days = 14
}

resource "aws_lambda_function" "upload_url" {
  function_name    = local.lambda_functions.upload_url
  role             = aws_iam_role.lambda.arn
  handler          = "upload_url.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.upload_url.output_path
  source_code_hash = data.archive_file.upload_url.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_BUCKET     = aws_s3_bucket.photos.id
      PHOTOS_TABLE      = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.lambda]
}

resource "aws_lambda_function" "list_photos" {
  function_name    = local.lambda_functions.list_photos
  role             = aws_iam_role.lambda.arn
  handler          = "list_photos.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list_photos.output_path
  source_code_hash = data.archive_file.list_photos.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE      = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.lambda]
}

resource "aws_lambda_function" "photo_detail" {
  function_name    = local.lambda_functions.photo_detail
  role             = aws_iam_role.lambda.arn
  handler          = "photo_detail.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.photo_detail.output_path
  source_code_hash = data.archive_file.photo_detail.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE      = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.lambda]
}

resource "aws_lambda_function" "like" {
  function_name    = local.lambda_functions.like
  role             = aws_iam_role.lambda.arn
  handler          = "like.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
      LIKES_TABLE  = aws_dynamodb_table.likes.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.lambda]
}
