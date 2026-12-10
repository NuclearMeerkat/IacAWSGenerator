resource "aws_dynamodb_table" "photos" {
  name         = "${local.name_prefix}-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photoId"

  attribute {
    name = "photoId"
    type = "S"
  }

  server_side_encryption {
    enabled = true
  }
}

resource "aws_dynamodb_table" "likes" {
  name         = "${local.name_prefix}-likes"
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

  server_side_encryption {
    enabled = true
  }
}
