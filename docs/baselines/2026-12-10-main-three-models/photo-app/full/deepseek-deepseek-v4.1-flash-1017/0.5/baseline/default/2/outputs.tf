output "api_endpoint" {
  description = "Base URL of the HTTP API"
  value       = aws_apigatewayv2_stage.default.invoke_url
}

output "user_pool_id" {
  description = "Cognito user pool ID"
  value       = aws_cognito_user_pool.this.id
}

output "user_pool_client_id" {
  description = "Cognito app client ID for the mobile app"
  value       = aws_cognito_user_pool_client.mobile.id
}

output "photo_bucket_name" {
  description = "Private S3 bucket holding original photos"
  value       = aws_s3_bucket.photos.id
}

output "cloudfront_domain_name" {
  description = "CloudFront domain used to serve photos"
  value       = aws_cloudfront_distribution.photos.domain_name
}

output "table_name" {
  description = "DynamoDB table holding photo metadata and likes"
  value       = aws_dynamodb_table.photos.name
}
