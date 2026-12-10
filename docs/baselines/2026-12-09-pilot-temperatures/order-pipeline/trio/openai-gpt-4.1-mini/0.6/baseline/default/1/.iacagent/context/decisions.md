## f3c7c44e-aae5-46fc-b0f5-d8f6f5042ec3

- Use eu-central-1 as the AWS region.
- Set usage to small for about 1 million requests per month.
- Use AWS REST API Gateway for the REST API with POST /orders and GET /orders/{id}.
- Three Python 3.12 Lambdas: one for POST /orders (producer), one consuming SQS orders queue (consumer), one for GET /orders/{id}.
- SQS queue named orders with a dead-letter queue orders-dlq for messages failing 3 times.
- DynamoDB table named orders with hash key orderId, on-demand billing.
- Private S3 bucket named order-receipts for JSON receipts.
- Each Lambda has its own IAM role with least privileges.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront included.

