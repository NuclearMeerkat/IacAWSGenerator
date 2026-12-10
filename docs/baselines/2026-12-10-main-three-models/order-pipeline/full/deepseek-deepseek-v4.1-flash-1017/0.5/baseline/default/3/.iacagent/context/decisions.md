## 1dbe131e-c7d9-46a6-9e6d-9510ad67f409

- Auto mode: no questions; use the stated 1M requests/month as the small usage tier.
- REST API Gateway is regional with a prod stage and Lambda proxy integrations for POST /orders and GET /orders/{id}.
- The POST Lambda creates an orderId, sends the order message to SQS orders, and returns the orderId; the consumer Lambda writes the order item to DynamoDB and a JSON receipt to S3; the GET Lambda returns the item or 404.
- SQS orders is a standard queue with a redrive policy to orders-dlq at maxReceiveCount 3; visibility timeout is at least the consumer Lambda timeout.
- DynamoDB orders uses on-demand billing, hash key orderId only, and no sort key.
- S3 bucket uses the requested name order-receipts, blocks all public access, and enables default SSE-S3 encryption; no KMS key is created.
- Each Lambda gets its own IAM role with least-privilege permissions: POST sends to orders, consumer receives/deletes from orders and writes to DynamoDB and S3, GET reads from DynamoDB.
- CloudWatch log groups for all three Lambdas retain logs for 14 days.
- Minimal Python 3.12 handler source is included for the three Lambdas; application logic is not checked.
- No VPC, NAT gateway, KMS key, or CloudFront distribution is created.

