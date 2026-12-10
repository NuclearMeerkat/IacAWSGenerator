output "api_endpoint" {
  description = "Base URL of the HTTP API"
  value       = aws_apigatewayv2_api.this.api_endpoint
}

output "user_pool_id" {
  description = "Cognito user pool id for mobile sign-in"
  value       = aws_cognito_user_pool.this.id
}

output "user_pool_client_id" {
  description = "Cognito app client id used as the JWT audience"
  value       = aws_cognito_user_pool_client.mobile.id
}

output "photo_bucket_name" {
  description = "S3 bucket holding photo originals"
  value       = aws_s3_bucket.photos.id
}

output "cloudfront_domain_name" {
  description = "CloudFront domain that serves the photos"
  value       = aws_cloudfront_distribution.photos.domain_name
}

output "photos_table_name" {
  description = "DynamoDB table holding photo metadata and likes"
  value       = aws_dynamodb_table.photos.name
}
