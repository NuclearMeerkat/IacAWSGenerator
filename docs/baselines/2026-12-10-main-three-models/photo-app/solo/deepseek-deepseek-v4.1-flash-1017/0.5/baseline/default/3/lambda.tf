data "archive_file" "upload" {
  type        = "zip"
  source_file = "${path.module}/src/upload_handler.py"
  output_path = "${path.module}/build/upload_handler.zip"
}

data "archive_file" "list" {
  type        = "zip"
  source_file = "${path.module}/src/list_handler.py"
  output_path = "${path.module}/build/list_handler.zip"
}

data "archive_file" "like" {
  type        = "zip"
  source_file = "${path.module}/src/like_handler.py"
  output_path = "${path.module}/build/like_handler.zip"
}

resource "aws_lambda_function" "upload" {
  function_name    = "${var.project_name}-upload"
  role             = aws_iam_role.upload.arn
  handler          = "upload_handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.upload.output_path
  source_code_hash = data.archive_file.upload.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
      PHOTOS_BUCKET = aws_s3_bucket.photos.id
    }
  }

  tags = {
    Name = "${var.project_name}-upload"
  }
}

resource "aws_lambda_function" "list" {
  function_name    = "${var.project_name}-list"
  role             = aws_iam_role.list.arn
  handler          = "list_handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.list.output_path
  source_code_hash = data.archive_file.list.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE  = aws_dynamodb_table.photos.name
      PHOTOS_BUCKET = aws_s3_bucket.photos.id
    }
  }

  tags = {
    Name = "${var.project_name}-list"
  }
}

resource "aws_lambda_function" "like" {
  function_name    = "${var.project_name}-like"
  role             = aws_iam_role.like.arn
  handler          = "like_handler.handler"
  runtime          = "python3.12"
  filename         = data.archive_file.like.output_path
  source_code_hash = data.archive_file.like.output_base64sha256
  timeout          = 10
  memory_size      = 256

  environment {
    variables = {
      PHOTOS_TABLE = aws_dynamodb_table.photos.name
      LIKES_TABLE  = aws_dynamodb_table.likes.name
    }
  }

  tags = {
    Name = "${var.project_name}-like"
  }
}
