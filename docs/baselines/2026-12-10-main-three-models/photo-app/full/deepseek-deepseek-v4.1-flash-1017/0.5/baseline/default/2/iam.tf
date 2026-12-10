data "aws_iam_policy_document" "lambda_assume" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

# --- create upload ---------------------------------------------------------

resource "aws_iam_role" "create_upload" {
  name               = "${local.lambda_names.create_upload}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.lambda_names.create_upload}-role"
  }
}

data "aws_iam_policy_document" "create_upload" {
  statement {
    sid       = "PresignPutObject"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/photos/*"]
  }

  statement {
    sid       = "WritePhotoMetadata"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.create_upload.arn}:*"]
  }
}

resource "aws_iam_role_policy" "create_upload" {
  name   = "${local.lambda_names.create_upload}-policy"
  role   = aws_iam_role.create_upload.id
  policy = data.aws_iam_policy_document.create_upload.json
}

# --- list photos -----------------------------------------------------------

resource "aws_iam_role" "list_photos" {
  name               = "${local.lambda_names.list_photos}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.lambda_names.list_photos}-role"
  }
}

data "aws_iam_policy_document" "list_photos" {
  statement {
    sid       = "ReadPhotoMetadata"
    actions   = ["dynamodb:Scan"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.list_photos.arn}:*"]
  }
}

resource "aws_iam_role_policy" "list_photos" {
  name   = "${local.lambda_names.list_photos}-policy"
  role   = aws_iam_role.list_photos.id
  policy = data.aws_iam_policy_document.list_photos.json
}

# --- like / unlike ---------------------------------------------------------

resource "aws_iam_role" "like_photo" {
  name               = "${local.lambda_names.like_photo}-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.lambda_names.like_photo}-role"
  }
}

data "aws_iam_policy_document" "like_photo" {
  statement {
    sid       = "ReadWriteLikes"
    actions   = ["dynamodb:GetItem", "dynamodb:PutItem", "dynamodb:DeleteItem", "dynamodb:UpdateItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }

  statement {
    sid       = "WriteLogs"
    actions   = ["logs:CreateLogStream", "logs:PutLogEvents"]
    resources = ["${aws_cloudwatch_log_group.like_photo.arn}:*"]
  }
}

resource "aws_iam_role_policy" "like_photo" {
  name   = "${local.lambda_names.like_photo}-policy"
  role   = aws_iam_role.like_photo.id
  policy = data.aws_iam_policy_document.like_photo.json
}
