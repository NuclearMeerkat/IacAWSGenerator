## a45ea1c6-99fe-469d-b5ba-1ce2ccf248af

- Region is eu-central-1.
- Usage is small (about 1 million requests per month).
- REST API Gateway is used, not HTTP API.
- Three Python 3.12 Lambdas: one for POST /orders, one consuming SQS orders queue, one for GET /orders/{id].
- SQS queue named orders with a dead-letter queue orders-dlq with maxReceiveCount 3.
- DynamoDB table named orders with hash key orderId and on-demand billing.
- Private S3 bucket named order-receipts for JSON receipts.
- Each Lambda has its own IAM role with least privilege.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront.

