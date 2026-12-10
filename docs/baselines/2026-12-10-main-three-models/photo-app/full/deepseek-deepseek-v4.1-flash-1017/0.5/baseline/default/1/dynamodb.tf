resource "aws_dynamodb_table" "photos" {
  name         = "photo-sharing-photos"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "photo_id"
  range_key    = "sk"

  attribute {
    name = "photo_id"
    type = "S"
  }

  attribute {
    name = "sk"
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
    name            = "photos-by-recency"
    hash_key        = "gsi1pk"
    range_key       = "created_at"
    projection_type = "ALL"
  }

  server_side_encryption {
    enabled = true
  }

  point_in_time_recovery {
    enabled = false
  }

  tags = {
    Name = "photo-sharing-photos"
  }
}
