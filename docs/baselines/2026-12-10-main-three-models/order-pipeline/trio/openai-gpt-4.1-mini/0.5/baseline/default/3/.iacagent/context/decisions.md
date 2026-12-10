## 96785ad5-cb3d-4216-b133-6d28b28353a1

- Use eu-central-1 region as requested.
- Set usage to small for about 1 million requests a month.
- Use AWS REST API Gateway as specified, not HTTP API.
- Use Python 3.12 for all Lambdas.
- Create three Lambdas: one for POST /orders, one for consuming SQS orders queue, and one for GET /orders/{id}.
- Create SQS queue 'orders' and dead-letter queue 'orders-dlq' with redrive policy after 3 failed receives.
- Create DynamoDB table 'orders' with orderId as the hash key and on-demand billing mode.
- Create private S3 bucket 'order-receipts' for JSON receipts storage.
- Each Lambda gets its own IAM role with least privilege.
- Set Lambda log retention to 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront added as requested.

