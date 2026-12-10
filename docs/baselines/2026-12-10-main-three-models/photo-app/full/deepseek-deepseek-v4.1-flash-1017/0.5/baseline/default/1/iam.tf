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

locals {
  lambda_log_group_arn = "arn:aws:logs:${data.aws_region.current.name}:${data.aws_caller_identity.current.account_id}:log-group:/aws/lambda/*"
  photos_bucket_arn    = "arn:aws:s3:::photo-sharing-originals"
}

# --- request-upload-url -----------------------------------------------------

resource "aws_iam_role" "request_upload_url" {
  name               = "photo-sharing-request-upload-url"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-request-upload-url"
  }
}

data "aws_iam_policy_document" "request_upload_url" {
  statement {
    sid       = "SignPresignedPuts"
    effect    = "Allow"
    actions   = ["s3:PutObject"]
    resources = ["${local.photos_bucket_arn}/uploads/*"]
  }

  statement {
    sid       = "WriteLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
    resources = [local.lambda_log_group_arn]
  }
}

resource "aws_iam_role_policy" "request_upload_url" {
  name   = "photo-sharing-request-upload-url"
  role   = aws_iam_role.request_upload_url.id
  policy = data.aws_iam_policy_document.request_upload_url.json
}

# --- create-photo -----------------------------------------------------------

resource "aws_iam_role" "create_photo" {
  name               = "photo-sharing-create-photo"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-create-photo"
  }
}

data "aws_iam_policy_document" "create_photo" {
  statement {
    sid       = "PhotoMetadataWrite"
    effect    = "Allow"
    actions   = ["dynamodb:PutItem", "dynamodb:GetItem", "dynamodb:UpdateItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "ReadOriginals"
    effect    = "Allow"
    actions   = ["s3:GetObject"]
    resources = ["${local.photos_bucket_arn}/*"]
  }

  statement {
    sid       = "WriteLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
    resources = [local.lambda_log_group_arn]
  }
}

resource "aws_iam_role_policy" "create_photo" {
  name   = "photo-sharing-create-photo"
  role   = aws_iam_role.create_photo.id
  policy = data.aws_iam_policy_document.create_photo.json
}

# --- list-photos ------------------------------------------------------------

resource "aws_iam_role" "list_photos" {
  name               = "photo-sharing-list-photos"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-list-photos"
  }
}

data "aws_iam_policy_document" "list_photos" {
  statement {
    sid     = "BrowsePhotos"
    effect  = "Allow"
    actions = ["dynamodb:Query", "dynamodb:GetItem"]
    resources = [
      aws_dynamodb_table.photos.arn,
      "${aws_dynamodb_table.photos.arn}/index/photos-by-recency",
    ]
  }

  statement {
    sid       = "ReadOriginals"
    effect    = "Allow"
    actions   = ["s3:GetObject"]
    resources = ["${local.photos_bucket_arn}/*"]
  }

  statement {
    sid       = "WriteLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
    resources = [local.lambda_log_group_arn]
  }
}

resource "aws_iam_role_policy" "list_photos" {
  name   = "photo-sharing-list-photos"
  role   = aws_iam_role.list_photos.id
  policy = data.aws_iam_policy_document.list_photos.json
}

# --- like-photo -------------------------------------------------------------

resource "aws_iam_role" "like_photo" {
  name               = "photo-sharing-like-photo"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-like-photo"
  }
}

data "aws_iam_policy_document" "like_photo" {
  statement {
    sid       = "RecordLikes"
    effect    = "Allow"
    actions   = ["dynamodb:UpdateItem", "dynamodb:GetItem", "dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteLogs"
    effect    = "Allow"
    actions   = ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"]
    resources = [local.lambda_log_group_arn]
  }
}

resource "aws_iam_role_policy" "like_photo" {
  name   = "photo-sharing-like-photo"
  role   = aws_iam_role.like_photo.id
  policy = data.aws_iam_policy_document.like_photo.json
}
