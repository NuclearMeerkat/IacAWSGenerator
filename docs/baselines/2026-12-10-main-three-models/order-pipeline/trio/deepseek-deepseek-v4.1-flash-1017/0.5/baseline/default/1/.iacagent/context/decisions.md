## aaafaaba-7c7f-4475-b619-64ff6c997a9f

- Load is about 1 million requests and 50 GB a month, which is the small tier.
- The orders queue and orders-dlq are standard SQS queues; the main queue uses a redrive policy with maxReceiveCount 3 to move failed messages to orders-dlq.
- API Gateway REST API uses Lambda proxy integration for POST /orders and GET /orders/{id}, with the order id taken from the path parameter.
- The DynamoDB table orders uses on-demand billing with orderId as the hash key and no range key.
- The order-receipts bucket is private: public access block enabled, ACLs disabled, and no bucket policy granting public read.
- Each Lambda gets its own IAM role scoped to what it touches: POST handler sends to the orders queue, consumer reads the queue and writes to DynamoDB and S3, GET handler reads the DynamoDB table.
- Every Lambda has a CloudWatch log group with 14-day retention.
- No VPC, NAT gateway, KMS key, or CloudFront distribution is created, as requested.
- Lambda handler code is included only as a minimal placeholder so the infrastructure deploys; application logic is not checked.

