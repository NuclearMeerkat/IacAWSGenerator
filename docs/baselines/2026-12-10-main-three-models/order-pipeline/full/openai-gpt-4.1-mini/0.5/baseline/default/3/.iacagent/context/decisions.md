## 4667e8b2-588d-48b6-ae8e-3ff74806430a

- Use eu-central-1 as the AWS region as requested.
- Load is about 1 million requests per month, classified as 'small'.
- Use REST API Gateway as requested, not HTTP API.
- Three separate Python 3.12 Lambda functions: one for POST /orders, one for consuming SQS and writing to DynamoDB and S3, and one for GET /orders/{id}.
- SQS queue named 'orders' with a dead-letter queue 'orders-dlq' for messages failing 3 times.
- DynamoDB table named 'orders' with hash key orderId, on-demand billing.
- Private S3 bucket named 'order-receipts' for JSON receipts.
- Each Lambda has its own IAM role with least privileges.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront as requested.
- Remove unsupported 'public_access_block' block from aws_s3_bucket resource because it is invalid in this context.
- Move 'event_source_mapping' from inside aws_lambda_function resource to a separate aws_lambda_event_source_mapping resource as required by Terraform AWS provider.
- The three Lambda function zip files (post_orders.zip, consumer.zip, get_orders.zip) are missing and must be provided or the source_code_hash function calls will fail.

