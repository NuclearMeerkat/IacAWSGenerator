resource "aws_dynamodb_table" "photos" {
  name         = local.table_name
  billing_mode = "PAY_PER_REQUEST"

  hash_key  = "photoId"
  range_key = "sk"

  attribute {
    name = "photoId"
    type = "S"
  }

  attribute {
    name = "sk"
    type = "S"
  }

  tags = {
    Name = local.table_name
  }
}
