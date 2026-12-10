## 682e170d-4186-4fba-ae64-d1519ccd9662

- Region eu-central-1 is used for all resources.
- Load is about 1 million requests per month, classified as small.
- REST API Gateway is used, not HTTP API.
- Lambda runtime is Python 3.12 for all three Lambdas.
- Each Lambda has its own IAM role with least privilege.
- DynamoDB table 'orders' uses on-demand billing with hash key orderId.
- SQS queue 'orders' with dead-letter queue 'orders-dlq' with maxReceiveCount 3.
- S3 bucket 'order-receipts' is private, storing JSON receipts.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront are included.
- The missing providers error is due to the Terraform environment not running 'terraform init' to install required providers archive, aws, and local.
- The configuration uses local_file and archive_file resources requiring the archive and local providers, which must be available in the environment.
- The user environment must run 'terraform init' before applying to install these providers and avoid this error.
- The S3 bucket acl argument is deprecated and must be removed; use aws_s3_bucket_acl resource if needed, but default private bucket without acl argument is sufficient for private buckets.
- The aws_api_gateway_deployment resource does not support the stage_name argument in recent AWS provider versions; stage must be created separately with aws_api_gateway_stage resource.
- The existing configuration uses aws_api_gateway_deployment with stage_name which causes a validation error, so it must be replaced with a separate aws_api_gateway_stage resource for 'prod' stage.

