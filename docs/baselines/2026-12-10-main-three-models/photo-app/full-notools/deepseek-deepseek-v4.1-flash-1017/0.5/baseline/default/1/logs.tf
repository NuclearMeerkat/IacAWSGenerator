resource "aws_cloudwatch_log_group" "request_upload" {
  name              = "/aws/lambda/photo-sharing-request-upload"
  retention_in_days = 14

  tags = {
    Name = "photo-sharing-request-upload-logs"
  }
}

resource "aws_cloudwatch_log_group" "list_photos" {
  name              = "/aws/lambda/photo-sharing-list-photos"
  retention_in_days = 14

  tags = {
    Name = "photo-sharing-list-photos-logs"
  }
}

resource "aws_cloudwatch_log_group" "like_photo" {
  name              = "/aws/lambda/photo-sharing-like-photo"
  retention_in_days = 14

  tags = {
    Name = "photo-sharing-like-photo-logs"
  }
}
