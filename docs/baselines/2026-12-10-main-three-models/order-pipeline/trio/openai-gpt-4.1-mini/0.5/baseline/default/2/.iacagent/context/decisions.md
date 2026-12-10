## fd81fd11-ffd9-48ba-99df-c7316966c8f4

- Use eu-central-1 as the AWS region as requested.
- Use on-demand billing mode for DynamoDB as specified.
- Use Python 3.12 runtime for all Lambdas as specified.
- Use a REST API Gateway, not HTTP API, with the specified endpoints.
- Set Lambda log retention to 14 days as requested.
- Create separate IAM roles for each Lambda with least privilege.
- Use a private S3 bucket for order receipts as requested.
- Use SQS queue 'orders' and dead-letter queue 'orders-dlq' with maxReceiveCount=3 as requested.
- No VPC, NAT gateway, KMS key, or CloudFront as requested.
- Expected load is about 1 million requests per month, so usage is 'small'.

