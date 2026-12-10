resource "aws_cloudwatch_log_group" "create_upload" {
  name              = "/aws/lambda/${local.lambda_names.create_upload}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.lambda_names.create_upload}"
  }
}

resource "aws_cloudwatch_log_group" "list_photos" {
  name              = "/aws/lambda/${local.lambda_names.list_photos}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.lambda_names.list_photos}"
  }
}

resource "aws_cloudwatch_log_group" "like_photo" {
  name              = "/aws/lambda/${local.lambda_names.like_photo}"
  retention_in_days = 14

  tags = {
    Name = "/aws/lambda/${local.lambda_names.like_photo}"
  }
}

data "archive_file" "create_upload" {
  type        = "zip"
  source_file = "${path.module}/lambda/create_upload.py"
  output_path = "${path.module}/build/create_upload.zip"
}

data "archive_file" "list_photos" {
  type        = "zip"
  source_file = "${path.module}/lambda/list_photos.py"
  output_path = "${path.module}/build/list_photos.zip"
}

data "archive_file" "like_photo" {
  type        = "zip"
  source_file = "${path.module}/lambda/like_photo.py"
  output_path = "${path.module}/build/like_photo.zip"
}

resource "aws_lambda_function" "create_upload" {
  function_name    = local.lambda_names.create_upload
  role             = aws_iam_role.create_upload.arn
  handler          = "create_upload.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.create_upload.output_path
  source_code_hash = data.archive_file.create_upload.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME  = aws_dynamodb_table.photos.name
      BUCKET_NAME = aws_s3_bucket.photos.id
      CDN_DOMAIN  = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.create_upload,
    aws_iam_role_policy.create_upload,
  ]
}

resource "aws_lambda_function" "list_photos" {
  function_name    = local.lambda_names.list_photos
  role             = aws_iam_role.list_photos.arn
  handler          = "list_photos.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list_photos.output_path
  source_code_hash = data.archive_file.list_photos.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
      CDN_DOMAIN = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.list_photos,
    aws_iam_role_policy.list_photos,
  ]
}

resource "aws_lambda_function" "like_photo" {
  function_name    = local.lambda_names.like_photo
  role             = aws_iam_role.like_photo.arn
  handler          = "like_photo.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like_photo.output_path
  source_code_hash = data.archive_file.like_photo.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [
    aws_cloudwatch_log_group.like_photo,
    aws_iam_role_policy.like_photo,
  ]
}
