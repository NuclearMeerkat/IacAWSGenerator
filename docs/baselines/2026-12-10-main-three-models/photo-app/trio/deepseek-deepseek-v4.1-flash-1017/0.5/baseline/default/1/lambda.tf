locals {
  handler_sources = {
    upload = "handler_upload.py"
    list   = "handler_list.py"
    like   = "handler_like.py"
  }
}

data "archive_file" "handlers" {
  for_each = local.handler_sources

  type        = "zip"
  source_file = "${path.module}/${each.value}"
  output_path = "${path.module}/build/${each.key}.zip"
}

data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

# --- upload URL function ---------------------------------------------------

resource "aws_cloudwatch_log_group" "upload" {
  name              = "/aws/lambda/photo-share-upload-url"
  retention_in_days = 14
}

resource "aws_iam_role" "upload" {
  name               = "photo-share-upload-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "upload" {
  statement {
    sid       = "PutUploadedObjects"
    effect    = "Allow"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/uploads/*"]
  }

  statement {
    sid       = "WritePhotoMetadata"
    effect    = "Allow"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteOwnLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.upload.arn}:*"]
  }
}

resource "aws_iam_role_policy" "upload" {
  name   = "photo-share-upload-policy"
  role   = aws_iam_role.upload.id
  policy = data.aws_iam_policy_document.upload.json
}

resource "aws_lambda_function" "upload" {
  function_name    = "photo-share-upload-url"
  role             = aws_iam_role.upload.arn
  runtime          = "python3.12"
  handler          = "handler_upload.handler"
  filename         = data.archive_file.handlers["upload"].output_path
  source_code_hash = data.archive_file.handlers["upload"].output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTO_BUCKET      = aws_s3_bucket.photos.id
      PHOTO_TABLE       = aws_dynamodb_table.photos.name
      UPLOAD_URL_EXPIRY = "300"
    }
  }

  depends_on = [aws_cloudwatch_log_group.upload]
}

# --- list photos function --------------------------------------------------

resource "aws_cloudwatch_log_group" "list" {
  name              = "/aws/lambda/photo-share-list"
  retention_in_days = 14
}

resource "aws_iam_role" "list" {
  name               = "photo-share-list-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "list" {
  statement {
    sid       = "ReadPhotoMetadata"
    effect    = "Allow"
    actions   = ["dynamodb:Scan"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "ReadCallerLikes"
    effect    = "Allow"
    actions   = ["dynamodb:BatchGetItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteOwnLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.list.arn}:*"]
  }
}

resource "aws_iam_role_policy" "list" {
  name   = "photo-share-list-policy"
  role   = aws_iam_role.list.id
  policy = data.aws_iam_policy_document.list.json
}

resource "aws_lambda_function" "list" {
  function_name    = "photo-share-list"
  role             = aws_iam_role.list.arn
  runtime          = "python3.12"
  handler          = "handler_list.handler"
  filename         = data.archive_file.handlers["list"].output_path
  source_code_hash = data.archive_file.handlers["list"].output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTO_TABLE = aws_dynamodb_table.photos.name
      CDN_DOMAIN  = aws_cloudfront_distribution.photos.domain_name
    }
  }

  depends_on = [aws_cloudwatch_log_group.list]
}

# --- like toggle function --------------------------------------------------

resource "aws_cloudwatch_log_group" "like" {
  name              = "/aws/lambda/photo-share-like"
  retention_in_days = 14
}

resource "aws_iam_role" "like" {
  name               = "photo-share-like-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "like" {
  statement {
    sid    = "ToggleLikes"
    effect = "Allow"
    actions = [
      "dynamodb:GetItem",
      "dynamodb:PutItem",
      "dynamodb:DeleteItem",
      "dynamodb:UpdateItem",
    ]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteOwnLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.like.arn}:*"]
  }
}

resource "aws_iam_role_policy" "like" {
  name   = "photo-share-like-policy"
  role   = aws_iam_role.like.id
  policy = data.aws_iam_policy_document.like.json
}

resource "aws_lambda_function" "like" {
  function_name    = "photo-share-like"
  role             = aws_iam_role.like.arn
  runtime          = "python3.12"
  handler          = "handler_like.handler"
  filename         = data.archive_file.handlers["like"].output_path
  source_code_hash = data.archive_file.handlers["like"].output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTO_TABLE = aws_dynamodb_table.photos.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like]
}
