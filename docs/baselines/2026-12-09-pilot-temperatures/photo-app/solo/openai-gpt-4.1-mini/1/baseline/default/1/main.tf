terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.0.0"
    }
  }
}

provider "aws" {
  default_tags {
    tags = {
      Project = "mobile-photo-app"
    }
  }
  region = "us-east-1"
}

resource "aws_s3_bucket" "photos" {
  bucket = "mobile-photo-app-photos"

  tags = {
    Name = "PhotosBucket"
  }
}

resource "aws_s3_bucket_public_access_block" "photos_block" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_dynamodb_table" "photos_metadata" {
  name         = "mobile-photo-app-photos-metadata"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "PhotoId"

  attribute {
    name = "PhotoId"
    type = "S"
  }

  attribute {
    name = "Likes"
    type = "N"
  }

  tags = {
    Name = "PhotosMetadataTable"
  }
}

resource "aws_iam_role" "lambda_exec" {
  name = "mobile-photo-app-lambda-exec"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = "sts:AssumeRole"
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })
}

resource "aws_iam_role_policy" "lambda_policy" {
  name = "mobile-photo-app-lambda-policy"
  role = aws_iam_role.lambda_exec.id

  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:UpdateItem",
          "dynamodb:GetItem"
        ],
        Resource = aws_dynamodb_table.photos_metadata.arn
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

# Lambda source handler file

resource "local_file" "like_handler" {
  content  = <<EOF
import json
import boto3
import os

dynamodb = boto3.resource('dynamodb')
table_name = os.environ['DYNAMODB_TABLE']
table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    photo_id = event.get('photoId')
    if not photo_id:
        return {'statusCode': 400, 'body': 'Missing photoId'}

    try:
        response = table.update_item(
            Key={'PhotoId': photo_id},
            UpdateExpression='ADD Likes :inc',
            ExpressionAttributeValues={':inc': 1},
            ReturnValues='UPDATED_NEW'
        )
        likes = response['Attributes']['Likes']
        return {'statusCode': 200, 'body': json.dumps({'Likes': likes})}
    except Exception as e:
        return {'statusCode': 500, 'body': str(e)}
EOF
  filename = "like_handler.py"
}

data "archive_file" "like_lambda_zip" {
  type        = "zip"
  source_file = local_file.like_handler.filename
  output_path = "like_handler.zip"
}

resource "aws_lambda_function" "like_function" {
  filename         = data.archive_file.like_lambda_zip.output_path
  function_name    = "mobile-photo-app-like"
  role             = aws_iam_role.lambda_exec.arn
  handler          = "like_handler.lambda_handler"
  source_code_hash = data.archive_file.like_lambda_zip.output_base64sha256
  runtime          = "python3.9"

  environment {
    variables = {
      DYNAMODB_TABLE = aws_dynamodb_table.photos_metadata.name
    }
  }

  tags = {
    Name = "LikeFunction"
  }
}
