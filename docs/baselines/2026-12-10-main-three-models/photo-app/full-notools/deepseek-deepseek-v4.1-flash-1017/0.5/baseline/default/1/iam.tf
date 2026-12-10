data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    effect = "Allow"

    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "request_upload" {
  name               = "photo-sharing-request-upload"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-request-upload"
  }
}

resource "aws_iam_role_policy" "request_upload" {
  name = "photo-sharing-request-upload"
  role = aws_iam_role.request_upload.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "WritePhotoObjects"
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.photos.arn}/photos/*"
      },
      {
        Sid      = "WritePhotoMetadata"
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.photos.arn
      }
    ]
  })
}

resource "aws_iam_role" "list_photos" {
  name               = "photo-sharing-list-photos"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-list-photos"
  }
}

resource "aws_iam_role_policy" "list_photos" {
  name = "photo-sharing-list-photos"
  role = aws_iam_role.list_photos.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "QueryPhotoIndex"
        Effect   = "Allow"
        Action   = ["dynamodb:Query"]
        Resource = [aws_dynamodb_table.photos.arn, "${aws_dynamodb_table.photos.arn}/index/photos-by-created"]
      }
    ]
  })
}

resource "aws_iam_role" "like_photo" {
  name               = "photo-sharing-like-photo"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "photo-sharing-like-photo"
  }
}

resource "aws_iam_role_policy" "like_photo" {
  name = "photo-sharing-like-photo"
  role = aws_iam_role.like_photo.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid    = "ReadAndWritePhotoItems"
        Effect = "Allow"
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem"
        ]
        Resource = aws_dynamodb_table.photos.arn
      }
    ]
  })
}
