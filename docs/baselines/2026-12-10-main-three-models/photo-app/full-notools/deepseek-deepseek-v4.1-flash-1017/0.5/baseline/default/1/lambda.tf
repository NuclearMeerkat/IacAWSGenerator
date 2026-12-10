data "archive_file" "request_upload" {
  type        = "zip"
  source_dir  = "${path.module}/src/request_upload"
  output_path = "${path.module}/build/request_upload.zip"
}

data "archive_file" "list_photos" {
  type        = "zip"
  source_dir  = "${path.module}/src/list_photos"
  output_path = "${path.module}/build/list_photos.zip"
}

data "archive_file" "like_photo" {
  type        = "zip"
  source_dir  = "${path.module}/src/like_photo"
  output_path = "${path.module}/build/like_photo.zip"
}

resource "aws_lambda_function" "request_upload" {
  function_name    = "photo-sharing-request-upload"
  role             = aws_iam_role.request_upload.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.request_upload.output_path
  source_code_hash = data.archive_file.request_upload.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      BUCKET_NAME            = aws_s3_bucket.photos.id
      TABLE_NAME             = aws_dynamodb_table.photos.name
      UPLOAD_EXPIRES_SECONDS = "300"
    }
  }

  depends_on = [aws_cloudwatch_log_group.request_upload]

  tags = {
    Name = "photo-sharing-request-upload"
  }
}

resource "aws_lambda_function" "list_photos" {
  function_name    = "photo-sharing-list-photos"
  role             = aws_iam_role.list_photos.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.list_photos.output_path
  source_code_hash = data.archive_file.list_photos.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME        = aws_dynamodb_table.photos.name
      CLOUDFRONT_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.list_photos]

  tags = {
    Name = "photo-sharing-list-photos"
  }
}

resource "aws_lambda_function" "like_photo" {
  function_name    = "photo-sharing-like-photo"
  role             = aws_iam_role.like_photo.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.like_photo.output_path
  source_code_hash = data.archive_file.like_photo.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like_photo]

  tags = {
    Name = "photo-sharing-like-photo"
  }
}
