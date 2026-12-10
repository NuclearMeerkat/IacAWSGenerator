terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = ">= 2.2.0"
    }
  }
}

provider "aws" {
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "mobile-photo-app"
    }
  }
}

resource "aws_s3_bucket" "photo_bucket" {
  bucket = "mobile-photo-app-photo-storage"

  acl = "private"

  tags = {
    Name = "photo-bucket"
  }
}

resource "aws_s3_bucket_public_access_block" "photo_bucket_block" {
  bucket = aws_s3_bucket.photo_bucket.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photo_table" {
  name         = "mobile-photo-app-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoID"

  attribute {
    name = "PhotoID"
    type = "S"
  }

  tags = {
    Name = "photo-table"
  }
}

resource "aws_iam_role" "lambda_exec_role" {
  name = "mobile-photo-app-lambda-exec"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Action = "sts:AssumeRole"
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
    }]
  })
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "mobile-photo-app-lambda-policy"
  role = aws_iam_role.lambda_exec_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:PutLogEvents"
        ]
        Resource = "arn:aws:logs:*:*:*"
      },
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.photo_bucket.arn}/*"
      },
      {
        Effect = "Allow"
        Action = [
          "dynamodb:PutItem",
          "dynamodb:GetItem",
          "dynamodb:UpdateItem",
          "dynamodb:Query"
        ]
        Resource = aws_dynamodb_table.photo_table.arn
      }
    ]
  })
}

// Lambda handler source code
// File: handler.py
// This handler supports two API actions:
// POST /upload - expects JSON with photo metadata and base64-encoded photo data
// POST /like - expects JSON with PhotoID to increment likes

// The code will save photo to S3 and metadata to DynamoDB, and update likes count

// Terraform data for archive file

resource "null_resource" "lambda_handler_file" {
  provisioner "local-exec" {
    command = <<EOT
mkdir -p build
cat > build/handler.py <<'EOF'
import json
import base64
import boto3
import os
from botocore.exceptions import ClientError

s3 = boto3.client('s3')
dynamodb = boto3.client('dynamodb')

bucket = os.environ['PHOTO_BUCKET']
table = os.environ['PHOTO_TABLE']


def lambda_handler(event, context):
    try:
        body = json.loads(event.get('body', '{}'))
        route = event.get('rawPath', '')

        if route == '/upload' and event.get('requestContext', {}).get('http', {}).get('method') == 'POST':
            return upload_photo(body)
        elif route == '/like' and event.get('requestContext', {}).get('http', {}).get('method') == 'POST':
            return like_photo(body)
        else:
            return respond(404, {'message': 'Not found'})

    except Exception as e:
        return respond(500, {'message': str(e)})


def upload_photo(body):
    photo_id = body.get('PhotoID')
    photo_data_b64 = body.get('PhotoData')
    metadata = body.get('Metadata', {})

    if not photo_id or not photo_data_b64:
        return respond(400, {'message': 'PhotoID and PhotoData required'})

    try:
        photo_bytes = base64.b64decode(photo_data_b64)
    except Exception:
        return respond(400, {'message': 'Invalid PhotoData encoding'})

    # Save photo to S3
    s3.put_object(Bucket=bucket, Key=photo_id, Body=photo_bytes)

    # Save metadata with likes = 0
    item = {
        'PhotoID': {'S': photo_id},
        'Likes': {'N': '0'}
    }
    for k,v in metadata.items():
        if isinstance(v, str):
            item[k] = {'S': v}
        elif isinstance(v, int):
            item[k] = {'N': str(v)}

    dynamodb.put_item(TableName=table, Item=item)

    return respond(200, {'message': 'Photo uploaded'})


def like_photo(body):
    photo_id = body.get('PhotoID')
    if not photo_id:
        return respond(400, {'message': 'PhotoID required'})

    try:
        dynamodb.update_item(
            TableName=table,
            Key={'PhotoID': {'S': photo_id}},
            UpdateExpression='SET Likes = if_not_exists(Likes, :start) + :inc',
            ExpressionAttributeValues={
                ':inc': {'N': '1'},
                ':start': {'N': '0'}
            },
            ReturnValues='UPDATED_NEW'
        )
    except ClientError as e:
        return respond(500, {'message': str(e)})

    return respond(200, {'message': 'Photo liked'})


def respond(status_code, body):
    return {
        'statusCode': status_code,
        'headers': {'Content-Type': 'application/json'},
        'body': json.dumps(body)
    }
EOF
EOT
  }
  triggers = {
    always_run = timestamp()
  }
}

data "archive_file" "lambda_zip" {
  type        = "zip"
  source_dir  = "build"
  output_path = "build/handler.zip"
  depends_on  = [null_resource.lambda_handler_file]
}

resource "aws_lambda_function" "photo_handler" {
  function_name = "mobile-photo-app-photo-handler"
  role          = aws_iam_role.lambda_exec_role.arn
  handler       = "handler.lambda_handler"
  runtime       = "python3.9"

  filename         = data.archive_file.lambda_zip.output_path
  source_code_hash = data.archive_file.lambda_zip.output_base64sha256

  environment {
    variables = {
      PHOTO_BUCKET = aws_s3_bucket.photo_bucket.bucket
      PHOTO_TABLE  = aws_dynamodb_table.photo_table.name
    }
  }

  tags = {
    Name = "photo-handler-lambda"
  }
}

resource "aws_lambda_permission" "apigw_lambda" {
  statement_id  = "AllowApiGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.photo_handler.function_name
  principal     = "apigateway.amazonaws.com"
}

resource "aws_apigatewayv2_api" "http_api" {
  name          = "mobile-photo-app-api"
  protocol_type = "HTTP"
}

resource "aws_apigatewayv2_integration" "lambda_integration" {
  api_id                 = aws_apigatewayv2_api.http_api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.photo_handler.invoke_arn
  integration_method     = "POST"
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "upload_route" {
  api_id    = aws_apigatewayv2_api.http_api.id
  route_key = "POST /upload"
  target    = "integrations/${aws_apigatewayv2_integration.lambda_integration.id}"
}

resource "aws_apigatewayv2_route" "like_route" {
  api_id    = aws_apigatewayv2_api.http_api.id
  route_key = "POST /like"
  target    = "integrations/${aws_apigatewayv2_integration.lambda_integration.id}"
}

resource "aws_apigatewayv2_stage" "default_stage" {
  api_id      = aws_apigatewayv2_api.http_api.id
  name        = "$default"
  auto_deploy = true
}
