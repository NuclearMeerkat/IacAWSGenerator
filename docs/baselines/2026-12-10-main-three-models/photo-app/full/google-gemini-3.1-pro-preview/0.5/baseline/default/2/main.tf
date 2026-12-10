provider "aws" {
  region = "us-east-1"
  default_tags {
    tags = {
      Project = "PhotoApp"
    }
  }
}

resource "aws_s3_bucket" "photos" {
  bucket_prefix = "photo-app-photos-"
}

resource "aws_s3_bucket_public_access_block" "photos" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "metadata" {
  name         = "photo-metadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }
}

data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "lambda_role" {
  name               = "photo-app-lambda-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json
}

resource "aws_iam_role_policy_attachment" "lambda_basic" {
  role       = aws_iam_role.lambda_role.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "lambda_policy" {
  statement {
    actions = [
      "s3:PutObject",
      "s3:GetObject",
      "s3:ListBucket"
    ]
    resources = [
      aws_s3_bucket.photos.arn,
      "${aws_s3_bucket.photos.arn}/*"
    ]
  }
  statement {
    actions = [
      "dynamodb:PutItem",
      "dynamodb:GetItem",
      "dynamodb:Scan",
      "dynamodb:Query",
      "dynamodb:UpdateItem"
    ]
    resources = [
      aws_dynamodb_table.metadata.arn
    ]
  }
}

resource "aws_iam_role_policy" "lambda_policy" {
  name   = "photo-app-lambda-policy"
  role   = aws_iam_role.lambda_role.id
  policy = data.aws_iam_policy_document.lambda_policy.json
}

data "archive_file" "upload_zip" {
  type        = "zip"
  source_file = "upload.py"
  output_path = "upload.zip"
}

resource "aws_lambda_function" "upload" {
  function_name    = "photo-app-upload"
  role             = aws_iam_role.lambda_role.arn
  handler          = "upload.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.upload_zip.output_path
  source_code_hash = data.archive_file.upload_zip.output_base64sha256
}

data "archive_file" "browse_zip" {
  type        = "zip"
  source_file = "browse.py"
  output_path = "browse.zip"
}

resource "aws_lambda_function" "browse" {
  function_name    = "photo-app-browse"
  role             = aws_iam_role.lambda_role.arn
  handler          = "browse.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.browse_zip.output_path
  source_code_hash = data.archive_file.browse_zip.output_base64sha256
}

data "archive_file" "like_zip" {
  type        = "zip"
  source_file = "like.py"
  output_path = "like.zip"
}

resource "aws_lambda_function" "like" {
  function_name    = "photo-app-like"
  role             = aws_iam_role.lambda_role.arn
  handler          = "like.handler"
  runtime          = "python3.9"
  filename         = data.archive_file.like_zip.output_path
  source_code_hash = data.archive_file.like_zip.output_base64sha256
}

resource "aws_apigatewayv2_api" "api" {
  name          = "photo-app-api"
  protocol_type = "HTTP"
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
}

resource "aws_apigatewayv2_integration" "upload" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.upload.invoke_arn
}

resource "aws_apigatewayv2_route" "upload" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "POST /upload"
  target    = "integrations/${aws_apigatewayv2_integration.upload.id}"
}

resource "aws_apigatewayv2_integration" "browse" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.browse.invoke_arn
}

resource "aws_apigatewayv2_route" "browse" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "GET /browse"
  target    = "integrations/${aws_apigatewayv2_integration.browse.id}"
}

resource "aws_apigatewayv2_integration" "like" {
  api_id           = aws_apigatewayv2_api.api.id
  integration_type = "AWS_PROXY"
  integration_uri  = aws_lambda_function.like.invoke_arn
}

resource "aws_apigatewayv2_route" "like" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "POST /like"
  target    = "integrations/${aws_apigatewayv2_integration.like.id}"
}

resource "aws_lambda_permission" "upload" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "browse" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like" {
  statement_id  = "AllowAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}
