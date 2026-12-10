## 1bca59a1-8cfc-4d9b-9d26-ed22f22488ad

- Region eu-central-1 is used as requested.
- Usage is small, about 1 million requests a month as stated.
- No VPC, NAT gateway, KMS key, or CloudFront will be added as requested.
- Each Lambda uses Python 3.12 runtime.
- REST API Gateway is used, not HTTP API.
- SQS queue orders and dead-letter queue orders-dlq are created.
- DynamoDB table orders has hash key orderId and on-demand billing.
- S3 bucket order-receipts is private and stores JSON receipts.
- Each Lambda has its own IAM role with least privilege.
- Lambda logs are retained for 14 days.
- Removed unsupported block_public_acls, block_public_policy, ignore_public_acls, restrict_public_buckets arguments from the aws_s3_bucket resource because they are not valid in this context.
- The Lambda deployment package files post_orders.zip, consumer.zip, and get_orders.zip are missing and must be provided for filebase64sha256() to succeed.
- Replaced deprecated 'acl' argument in aws_s3_bucket with aws_s3_bucket_acl resource for bucket 'order-receipts' as recommended by AWS provider.
- Removed unsupported 'stage_name' argument from aws_api_gateway_deployment resource and moved stage creation to a separate aws_api_gateway_stage resource to comply with Terraform AWS provider v5+.
- Assumed Lambda deployment package source directories './post_orders', './consumer', and './get_orders' exist and contain valid code for packaging.

