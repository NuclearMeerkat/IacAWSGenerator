## 6d1b4b3d-13fc-480d-a5fc-5fa430d699cd

- Use eu-central-1 region as requested.
- Use small usage tier for about 1 million requests a month.
- Lambdas use Python 3.12 runtime as specified.
- REST API Gateway with POST /orders and GET /orders/{id} endpoints.
- POST /orders Lambda sends messages to SQS queue 'orders'.
- SQS queue 'orders' has a dead-letter queue 'orders-dlq' with maxReceiveCount 3.
- A second Lambda consumes 'orders' queue, writes to DynamoDB 'orders' table with hash key orderId and on-demand billing, stores JSON receipt in private S3 bucket 'order-receipts'.
- A third Lambda handles GET /orders/{id} by reading from DynamoDB table.
- Each Lambda has its own IAM role with minimal required permissions.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront included.

