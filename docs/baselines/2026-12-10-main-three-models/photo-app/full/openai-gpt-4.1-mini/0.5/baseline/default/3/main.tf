provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "PhotoAppBackend"
    }
  }
}

resource "aws_s3_bucket" "photo_storage" {
  bucket = "photoapp-photo-storage-bucket-unique-12345"
}

resource "aws_s3_bucket_acl" "photo_storage_acl" {
  bucket = aws_s3_bucket.photo_storage.id
  acl    = "private"
}

resource "aws_s3_bucket_versioning" "photo_storage_versioning" {
  bucket = aws_s3_bucket.photo_storage.id
  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photo_storage_encryption" {
  bucket = aws_s3_bucket.photo_storage.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_public_access_block" "photo_storage_block" {
  bucket = aws_s3_bucket.photo_storage.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos" {
  name         = "PhotoAppPhotos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoID"

  attribute {
    name = "PhotoID"
    type = "S"
  }

  attribute {
    name = "UserID"
    type = "S"
  }

  attribute {
    name = "Likes"
    type = "N"
  }

  tags = {
    Name = "PhotoAppPhotos"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "photo_app_lambda_exec_role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Action = "sts:AssumeRole",
        Effect = "Allow",
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })

  tags = {
    Name = "photo_app_lambda_exec_role"
  }
}

resource "aws_iam_policy" "lambda_policy" {
  name        = "photo_app_lambda_policy"
  description = "Policy for Lambda to access S3 and DynamoDB"

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ],
        Resource = ["${aws_s3_bucket.photo_storage.arn}/*"]
      },
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ],
        Resource = [aws_dynamodb_table.photos.arn]
      },
      {
        Effect = "Allow",
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ],
        Resource = "arn:aws:logs:*:*:*"
      }
    ]
  })
}

resource "aws_iam_role_policy_attachment" "lambda_attach" {
  role       = aws_iam_role.lambda_exec_role.name
  policy_arn = aws_iam_policy.lambda_policy.arn
}

# Lambda function for upload
resource "aws_lambda_function" "upload_photo" {
  function_name = "photo_app_upload_photo"
  runtime       = "python3.9"
  handler       = "upload.handler"

  role = aws_iam_role.lambda_exec_role.arn

  # Placeholder for deployment package
  filename         = "upload_photo.zip"
  source_code_hash = "dummy"

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_storage.bucket
      DDB_TABLE    = aws_dynamodb_table.photos.name
    }
  }
}

# Lambda function for browse
resource "aws_lambda_function" "browse_photos" {
  function_name = "photo_app_browse_photos"
  runtime       = "python3.9"
  handler       = "browse.handler"

  role = aws_iam_role.lambda_exec_role.arn

  # Placeholder for deployment package
  filename         = "browse_photos.zip"
  source_code_hash = "dummy"

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_storage.bucket
      DDB_TABLE    = aws_dynamodb_table.photos.name
    }
  }
}

# Lambda function for like
resource "aws_lambda_function" "like_photo" {
  function_name = "photo_app_like_photo"
  runtime       = "python3.9"
  handler       = "like.handler"

  role = aws_iam_role.lambda_exec_role.arn

  # Placeholder for deployment package
  filename         = "like_photo.zip"
  source_code_hash = "dummy"

  environment {
    variables = {
      DDB_TABLE = aws_dynamodb_table.photos.name
    }
  }
}

resource "aws_api_gateway_rest_api" "photo_api" {
  name        = "PhotoAppAPI"
  description = "API for photo app backend"
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_rest_api.photo_api.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_method" "photos_get" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_get_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_get.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.browse_photos.invoke_arn
}

resource "aws_api_gateway_method" "photos_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos.id
  http_method = aws_api_gateway_method.photos_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload_photo.invoke_arn
}

resource "aws_api_gateway_resource" "photos_like" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "photos_like_post" {
  rest_api_id   = aws_api_gateway_rest_api.photo_api.id
  resource_id   = aws_api_gateway_resource.photos_like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "photos_like_post_lambda" {
  rest_api_id = aws_api_gateway_rest_api.photo_api.id
  resource_id = aws_api_gateway_resource.photos_like.id
  http_method = aws_api_gateway_method.photos_like_post.http_method

  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like_photo.invoke_arn
}

resource "aws_lambda_permission" "apigw_browse" {
  statement_id  = "AllowAPIGatewayBrowse"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.browse_photos.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/GET/photos"
}

resource "aws_lambda_permission" "apigw_upload" {
  statement_id  = "AllowAPIGatewayUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos"
}

resource "aws_lambda_permission" "apigw_like" {
  statement_id  = "AllowAPIGatewayLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like_photo.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photo_api.execution_arn}/*/POST/photos/like"
}

resource "aws_api_gateway_deployment" "photo_api_deployment" {
  depends_on = [
    aws_api_gateway_integration.photos_get_lambda,
    aws_api_gateway_integration.photos_post_lambda,
    aws_api_gateway_integration.photos_like_post_lambda
  ]

  rest_api_id = aws_api_gateway_rest_api.photo_api.id
}
