resource "aws_s3_bucket" "photos" {
  bucket_prefix = "${local.project}-photos-"
  tags          = { Name = "${local.project}-photos" }
}

resource "aws_s3_bucket_public_access_block" "photos" {
  bucket                  = aws_s3_bucket.photos.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "photos" {
  bucket = aws_s3_bucket.photos.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_dynamodb_table" "photos" {
  name         = "${local.project}-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"

  attribute {
    name = "photoId"
    type = "S"
  }

  tags = { Name = "${local.project}-photos" }
}

resource "aws_dynamodb_table" "likes" {
  name         = "${local.project}-likes"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"
  range_key    = "userId"

  attribute {
    name = "photoId"
    type = "S"
  }

  attribute {
    name = "userId"
    type = "S"
  }

  tags = { Name = "${local.project}-likes" }
}
