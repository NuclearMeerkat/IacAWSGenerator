data "archive_file" "upload_url" {
  type        = "zip"
  source_file = "${path.module}/src/upload_url/handler.py"
  output_path = "${path.module}/build/upload_url.zip"
}

data "archive_file" "list_photos" {
  type        = "zip"
  source_file = "${path.module}/src/list_photos/handler.py"
  output_path = "${path.module}/build/list_photos.zip"
}

data "archive_file" "like_photo" {
  type        = "zip"
  source_file = "${path.module}/src/like_photo/handler.py"
  output_path = "${path.module}/build/like_photo.zip"
}

resource "aws_cloudwatch_log_group" "upload_url" {
  name              = "/aws/lambda/${local.upload_url_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.upload_url_function_name}"
  }
}

resource "aws_cloudwatch_log_group" "list_photos" {
  name              = "/aws/lambda/${local.list_photos_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.list_photos_function_name}"
  }
}

resource "aws_cloudwatch_log_group" "like_photo" {
  name              = "/aws/lambda/${local.like_photo_function_name}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.like_photo_function_name}"
  }
}

resource "aws_lambda_function" "upload_url" {
  function_name    = local.upload_url_function_name
  role             = aws_iam_role.upload_url.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  architectures    = ["arm64"]
  memory_size      = 256
  timeout          = 10
  filename         = data.archive_file.upload_url.output_path
  source_code_hash = data.archive_file.upload_url.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photos.id
      TABLE_NAME   = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.upload_url]

  tags = {
    Name = local.upload_url_function_name
  }
}

resource "aws_lambda_function" "list_photos" {
  function_name    = local.list_photos_function_name
  role             = aws_iam_role.list_photos.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  architectures    = ["arm64"]
  memory_size      = 256
  timeout          = 10
  filename         = data.archive_file.list_photos.output_path
  source_code_hash = data.archive_file.list_photos.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.list_photos]

  tags = {
    Name = local.list_photos_function_name
  }
}

resource "aws_lambda_function" "like_photo" {
  function_name    = local.like_photo_function_name
  role             = aws_iam_role.like_photo.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  architectures    = ["arm64"]
  memory_size      = 256
  timeout          = 10
  filename         = data.archive_file.like_photo.output_path
  source_code_hash = data.archive_file.like_photo.output_base64sha256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like_photo]

  tags = {
    Name = local.like_photo_function_name
  }
}
