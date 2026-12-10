## 7956a56e-ea68-40da-973d-64551d96d25b

- Using eu-central-1 as the AWS region as requested.
- Usage is small, about 1 million requests a month as stated.
- REST API means API Gateway REST API, not HTTP API.
- Each Lambda uses Python 3.12 runtime.
- SQS queue orders and dead-letter queue orders-dlq are standard queues.
- DynamoDB table orders uses orderId as hash key, on-demand billing.
- S3 bucket order-receipts is private, no public access.
- Each Lambda has a dedicated IAM role with least privilege.
- Lambda logs retention is 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront included as requested.
- The region is fixed to eu-central-1 in the provider block, so no input variable 'region' is needed.
- The deprecated arguments in aws_s3_bucket (versioning, acl, lifecycle_rule) will be replaced with aws_s3_bucket_versioning, aws_s3_bucket_acl, and aws_s3_bucket_lifecycle_configuration resources respectively.
- The aws_api_gateway_deployment resource does not accept 'stage_name'; instead, a separate aws_api_gateway_stage resource will be used for the 'prod' stage.

