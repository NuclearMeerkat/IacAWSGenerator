data "aws_iam_policy_document" "lambda_assume" {
  statement {
    sid     = "LambdaAssumeRole"
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

data "archive_file" "upload" {
  type        = "zip"
  source_file = "${path.module}/lambda/upload_handler.py"
  output_path = "${path.module}/upload_handler.zip"
}

data "archive_file" "feed" {
  type        = "zip"
  source_file = "${path.module}/lambda/feed_handler.py"
  output_path = "${path.module}/feed_handler.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/lambda/like_handler.py"
  output_path = "${path.module}/like_handler.zip"
}

data "archive_file" "unlike" {
  type        = "zip"
  source_file = "${path.module}/lambda/unlike_handler.py"
  output_path = "${path.module}/unlike_handler.zip"
}

# --- Upload function -------------------------------------------------------

resource "aws_cloudwatch_log_group" "upload" {
  name              = "/aws/lambda/${local.project}-upload"
  retention_in_days = 14

  tags = {
    Name = "${local.project}-upload-logs"
  }
}

resource "aws_iam_role" "upload" {
  name               = "${local.project}-upload"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.project}-upload"
  }
}

resource "aws_iam_role_policy" "upload" {
  name = "${local.project}-upload"
  role = aws_iam_role.upload.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "WriteOwnUploads"
        Effect   = "Allow"
        Action   = ["s3:PutObject"]
        Resource = "${aws_s3_bucket.uploads.arn}/uploads/*"
      },
      {
        Sid      = "CreatePhotoMetadata"
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Sid      = "WriteFunctionLogs"
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.upload.arn}:*"
      }
    ]
  })
}

resource "aws_lambda_function" "upload" {
  function_name    = "${local.project}-upload"
  description      = "Returns a presigned S3 PUT URL for a new photo"
  role             = aws_iam_role.upload.arn
  runtime          = "python3.12"
  handler          = "upload_handler.handler"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256
  timeout          = 15
  memory_size      = 256

  environment {
    variables = {
      UPLOAD_BUCKET         = aws_s3_bucket.uploads.id
      PHOTOS_TABLE          = aws_dynamodb_table.photos.name
      UPLOAD_URL_EXPIRES_IN = "300"
    }
  }

  depends_on = [aws_cloudwatch_log_group.upload]

  tags = {
    Name = "${local.project}-upload"
  }
}

# --- Feed function ---------------------------------------------------------

resource "aws_cloudwatch_log_group" "feed" {
  name              = "/aws/lambda/${local.project}-feed"
  retention_in_days = 14

  tags = {
    Name = "${local.project}-feed-logs"
  }
}

resource "aws_iam_role" "feed" {
  name               = "${local.project}-feed"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.project}-feed"
  }
}

resource "aws_iam_role_policy" "feed" {
  name = "${local.project}-feed"
  role = aws_iam_role.feed.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "ReadPhotoFeed"
        Effect   = "Allow"
        Action   = ["dynamodb:Query"]
        Resource = [aws_dynamodb_table.photos.arn, "${aws_dynamodb_table.photos.arn}/index/by_created_at"]
      },
      {
        Sid      = "ReadSigningKey"
        Effect   = "Allow"
        Action   = ["ssm:GetParameter"]
        Resource = aws_ssm_parameter.cloudfront_signing_key.arn
      },
      {
        Sid      = "WriteFunctionLogs"
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.feed.arn}:*"
      }
    ]
  })
}

resource "aws_lambda_function" "feed" {
  function_name    = "${local.project}-feed"
  description      = "Lists recent photos with CloudFront signed URLs"
  role             = aws_iam_role.feed.arn
  runtime          = "python3.12"
  handler          = "feed_handler.handler"
  filename         = data.archive_file.feed.output_path
  source_code_hash = data.archive_file.feed.output_base64sha256
  timeout          = 15
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE           = aws_dynamodb_table.photos.name
      DISTRIBUTION_DOMAIN    = aws_cloudfront_distribution.images.domain_name
      CLOUDFRONT_KEY_PAIR_ID = aws_cloudfront_public_key.photos.id
      SIGNING_KEY_PARAM      = aws_ssm_parameter.cloudfront_signing_key.name
      SIGNED_URL_TTL_SECONDS = "900"
    }
  }

  depends_on = [aws_cloudwatch_log_group.feed]

  tags = {
    Name = "${local.project}-feed"
  }
}

# --- Like function ---------------------------------------------------------

resource "aws_cloudwatch_log_group" "like" {
  name              = "/aws/lambda/${local.project}-like"
  retention_in_days = 14

  tags = {
    Name = "${local.project}-like-logs"
  }
}

resource "aws_iam_role" "like" {
  name               = "${local.project}-like"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.project}-like"
  }
}

resource "aws_iam_role_policy" "like" {
  name = "${local.project}-like"
  role = aws_iam_role.like.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "CreateLike"
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem"]
        Resource = aws_dynamodb_table.likes.arn
      },
      {
        Sid      = "IncrementLikeCount"
        Effect   = "Allow"
        Action   = ["dynamodb:UpdateItem"]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Sid      = "WriteFunctionLogs"
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.like.arn}:*"
      }
    ]
  })
}

resource "aws_lambda_function" "like" {
  function_name    = "${local.project}-like"
  description      = "Records a like for the calling user"
  role             = aws_iam_role.like.arn
  runtime          = "python3.12"
  handler          = "like_handler.handler"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 15
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
      LIKES_TABLE  = aws_dynamodb_table.likes.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.like]

  tags = {
    Name = "${local.project}-like"
  }
}

# --- Unlike function -------------------------------------------------------

resource "aws_cloudwatch_log_group" "unlike" {
  name              = "/aws/lambda/${local.project}-unlike"
  retention_in_days = 14

  tags = {
    Name = "${local.project}-unlike-logs"
  }
}

resource "aws_iam_role" "unlike" {
  name               = "${local.project}-unlike"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "${local.project}-unlike"
  }
}

resource "aws_iam_role_policy" "unlike" {
  name = "${local.project}-unlike"
  role = aws_iam_role.unlike.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "DeleteLike"
        Effect   = "Allow"
        Action   = ["dynamodb:DeleteItem"]
        Resource = aws_dynamodb_table.likes.arn
      },
      {
        Sid      = "DecrementLikeCount"
        Effect   = "Allow"
        Action   = ["dynamodb:UpdateItem"]
        Resource = aws_dynamodb_table.photos.arn
      },
      {
        Sid      = "WriteFunctionLogs"
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.unlike.arn}:*"
      }
    ]
  })
}

resource "aws_lambda_function" "unlike" {
  function_name    = "${local.project}-unlike"
  description      = "Removes a like for the calling user"
  role             = aws_iam_role.unlike.arn
  runtime          = "python3.12"
  handler          = "unlike_handler.handler"
  filename         = data.archive_file.unlike.output_path
  source_code_hash = data.archive_file.unlike.output_base64sha256
  timeout          = 15
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
      LIKES_TABLE  = aws_dynamodb_table.likes.name
    }
  }

  depends_on = [aws_cloudwatch_log_group.unlike]

  tags = {
    Name = "${local.project}-unlike"
  }
}
