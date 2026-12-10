data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "upload" {
  name               = "${var.project_name}-upload-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "upload" {
  statement {
    sid       = "WritePhotoObjects"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]
  }

  statement {
    sid       = "WritePhotoMetadata"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "upload" {
  name   = "${var.project_name}-upload-policy"
  role   = aws_iam_role.upload.id
  policy = data.aws_iam_policy_document.upload.json
}

resource "aws_iam_role" "list" {
  name               = "${var.project_name}-list-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "list" {
  statement {
    sid     = "ReadPhotoMetadata"
    actions = ["dynamodb:Query"]
    resources = [
      aws_dynamodb_table.photos.arn,
      "${aws_dynamodb_table.photos.arn}/index/created_at_index",
    ]
  }

  statement {
    sid       = "ReadPhotoObjects"
    actions   = ["s3:GetObject"]
    resources = ["${aws_s3_bucket.photos.arn}/*"]
  }
}

resource "aws_iam_role_policy" "list" {
  name   = "${var.project_name}-list-policy"
  role   = aws_iam_role.list.id
  policy = data.aws_iam_policy_document.list.json
}

resource "aws_iam_role" "like" {
  name               = "${var.project_name}-like-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

data "aws_iam_policy_document" "like" {
  statement {
    sid       = "ManageLikes"
    actions   = ["dynamodb:GetItem", "dynamodb:PutItem", "dynamodb:DeleteItem"]
    resources = [aws_dynamodb_table.likes.arn]
  }

  statement {
    sid       = "UpdateLikeCounter"
    actions   = ["dynamodb:UpdateItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "like" {
  name   = "${var.project_name}-like-policy"
  role   = aws_iam_role.like.id
  policy = data.aws_iam_policy_document.like.json
}
