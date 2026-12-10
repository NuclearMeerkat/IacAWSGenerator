## 97acd4ac-ae00-4715-88db-5837f2c26cdb

- Use eu-central-1 region as requested.
- Request load matches 'small' tier: about 1 million requests/month.
- Three Python 3.12 Lambdas: one for POST /orders, one for consuming the SQS queue and writing DynamoDB and S3, and one for GET /orders/{id}.
- Use REST API Gateway supporting POST /orders and GET /orders/{id}.
- SQS queue named 'orders' for incoming orders, with a dead-letter queue 'orders-dlq' that captures messages failing 3 times.
- DynamoDB table named 'orders' with orderId as the hash key, using on-demand billing.
- Private S3 bucket named 'order-receipts' for JSON receipts.
- Each Lambda has an IAM role scoped with least privilege for its needs.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, CloudFront.

