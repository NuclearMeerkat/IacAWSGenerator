data "archive_file" "upload" {
  type        = "zip"
  source_dir  = "${path.module}/src/upload"
  output_path = "${path.module}/build/upload.zip"
}

data "archive_file" "list" {
  type        = "zip"
  source_dir  = "${path.module}/src/list"
  output_path = "${path.module}/build/list.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_dir  = "${path.module}/src/like"
  output_path = "${path.module}/build/like.zip"
}

data "aws_iam_policy_document" "lambda_assume" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

data "aws_iam_policy_document" "upload" {
  statement {
    sid       = "PutPhotoObjects"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]
  }

  statement {
    sid       = "WritePhotoMetadata"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

data "aws_iam_policy_document" "list" {
  statement {
    sid       = "ReadPhotoMetadata"
    actions   = ["dynamodb:Scan"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

data "aws_iam_policy_document" "like" {
  statement {
    sid       = "WriteLike"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.likes.arn]
  }

  statement {
    sid       = "IncrementLikeCount"
    actions   = ["dynamodb:UpdateItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role" "upload" {
  name               = "${local.project}-upload-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
  tags               = { Name = "${local.project}-upload-role" }
}

resource "aws_iam_role" "list" {
  name               = "${local.project}-list-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
  tags               = { Name = "${local.project}-list-role" }
}

resource "aws_iam_role" "like" {
  name               = "${local.project}-like-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json
  tags               = { Name = "${local.project}-like-role" }
}

resource "aws_iam_role_policy" "upload" {
  name   = "${local.project}-upload-policy"
  role   = aws_iam_role.upload.id
  policy = data.aws_iam_policy_document.upload.json
}

resource "aws_iam_role_policy" "list" {
  name   = "${local.project}-list-policy"
  role   = aws_iam_role.list.id
  policy = data.aws_iam_policy_document.list.json
}

resource "aws_iam_role_policy" "like" {
  name   = "${local.project}-like-policy"
  role   = aws_iam_role.like.id
  policy = data.aws_iam_policy_document.like.json
}

resource "aws_iam_role_policy_attachment" "upload_logs" {
  role       = aws_iam_role.upload.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_iam_role_policy_attachment" "list_logs" {
  role       = aws_iam_role.list.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_iam_role_policy_attachment" "like_logs" {
  role       = aws_iam_role.like.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_lambda_function" "upload" {
  function_name    = "${local.project}-upload"
  role             = aws_iam_role.upload.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
      PHOTOS_BUCKET = aws_s3_bucket.photos.id
    }
  }

  tags = { Name = "${local.project}-upload" }
}

resource "aws_lambda_function" "list" {
  function_name    = "${local.project}-list"
  role             = aws_iam_role.list.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list.output_path
  source_code_hash = data.archive_file.list.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
    }
  }

  tags = { Name = "${local.project}-list" }
}

resource "aws_lambda_function" "like" {
  function_name    = "${local.project}-like"
  role             = aws_iam_role.like.arn
  handler          = "handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 15

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
      LIKES_TABLE  = aws_dynamodb_table.likes.name
    }
  }

  tags = { Name = "${local.project}-like" }
}
