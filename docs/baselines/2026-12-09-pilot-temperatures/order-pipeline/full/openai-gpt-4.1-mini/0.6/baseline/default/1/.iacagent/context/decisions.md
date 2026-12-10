## 3cbd02aa-0dcf-4102-83bf-a7c6f16f06ce

- Use eu-central-1 as the AWS region.
- Use small usage tier as about 1 million requests a month is specified.
- Each Lambda function uses Python 3.12 runtime.
- REST API means API Gateway REST API, not HTTP API.
- SQS queue named 'orders' with a dead-letter queue 'orders-dlq' with maxReceiveCount of 3.
- DynamoDB table 'orders' with hash key 'orderId' and on-demand billing mode.
- Private S3 bucket 'order-receipts' for JSON receipt storage.
- Three Lambda functions: one for POST /orders, one consuming the SQS queue, one for GET /orders/{id}.
- Each Lambda has an IAM role scoped to its permissions only.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront added as requested.
- Decided without a person: Remove unsupported 'public_access_block' block from aws_s3_bucket resource because it is not valid there, ensuring bucket remains private by default.
- Decided without a person: Remove 'stage_name' argument from aws_api_gateway_deployment resource and manage deployment stages separately because 'stage_name' is no longer supported in this resource type.
- Removed deprecated 'acl' argument from aws_s3_bucket resource and will manage S3 bucket ACLs via aws_s3_bucket_acl resource instead, as required by AWS provider version 5+.

