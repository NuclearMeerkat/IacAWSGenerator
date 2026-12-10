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

resource "aws_iam_role" "upload" {
  name               = "${local.name_prefix}-upload-url-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy_attachment" "upload_basic" {
  role       = aws_iam_role.upload.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "upload" {
  statement {
    sid       = "PresignedPutToPhotoPrefix"
    effect    = "Allow"
    actions   = ["s3:PutObject"]
    resources = ["${aws_s3_bucket.photos.arn}/photos/*"]
  }

  statement {
    sid       = "WritePhotoMetadata"
    effect    = "Allow"
    actions   = ["dynamodb:PutItem"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "upload" {
  name   = "${local.name_prefix}-upload-url-policy"
  role   = aws_iam_role.upload.id
  policy = data.aws_iam_policy_document.upload.json
}

resource "aws_iam_role" "browse" {
  name               = "${local.name_prefix}-browse-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy_attachment" "browse_basic" {
  role       = aws_iam_role.browse.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "browse" {
  statement {
    sid       = "ReadPhotoMetadata"
    effect    = "Allow"
    actions   = ["dynamodb:Scan", "dynamodb:Query"]
    resources = [aws_dynamodb_table.photos.arn]
  }
}

resource "aws_iam_role_policy" "browse" {
  name   = "${local.name_prefix}-browse-policy"
  role   = aws_iam_role.browse.id
  policy = data.aws_iam_policy_document.browse.json
}

resource "aws_iam_role" "like" {
  name               = "${local.name_prefix}-like-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy_attachment" "like_basic" {
  role       = aws_iam_role.like.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "like" {
  statement {
    sid       = "WriteAndRemoveLikes"
    effect    = "Allow"
    actions   = ["dynamodb:PutItem", "dynamodb:DeleteItem", "dynamodb:GetItem"]
    resources = [aws_dynamodb_table.likes.arn]
  }
}

resource "aws_iam_role_policy" "like" {
  name   = "${local.name_prefix}-like-policy"
  role   = aws_iam_role.like.id
  policy = data.aws_iam_policy_document.like.json
}
