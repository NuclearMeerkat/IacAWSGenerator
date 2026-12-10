resource "aws_dynamodb_table" "photos" {
  name         = "${local.project}-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  attribute {
    name = "gsi1pk"
    type = "S"
  }

  attribute {
    name = "created_at"
    type = "S"
  }

  global_secondary_index {
    name            = "by_created_at"
    hash_key        = "gsi1pk"
    range_key       = "created_at"
    projection_type = "ALL"
  }

  point_in_time_recovery {
    enabled = false
  }

  server_side_encryption {
    enabled = true
  }

  tags = {
    Name = "${local.project}-photos"
  }
}

resource "aws_dynamodb_table" "likes" {
  name         = "${local.project}-likes"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"
  range_key    = "user_id"

  attribute {
    name = "photo_id"
    type = "S"
  }

  attribute {
    name = "user_id"
    type = "S"
  }

  point_in_time_recovery {
    enabled = false
  }

  server_side_encryption {
    enabled = true
  }

  tags = {
    Name = "${local.project}-likes"
  }
}
