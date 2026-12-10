## 9973e8bc-1b9d-4aa2-86c0-c47d60eabb9c

- Load is about 1 million requests a month, so usage is set to small.
- The three Lambda functions use Python 3.12 with small default memory and timeout settings; handler code is minimal and application logic is not checked.
- The SQS consumer Lambda is invoked by an event-source mapping with a batch size of 1 so a failed order is retried and moved to orders-dlq after 3 receives.
- The S3 bucket order-receipts is private, blocks all public access, and uses SSE-S3 rather than a KMS key. If the globally unique bucket name is unavailable, a short suffix will be added.
- Receipts are stored as JSON objects keyed by orderId; GET /orders/{id} reads only the DynamoDB table.
- Each Lambda gets its own least-privilege IAM role: POST writes to SQS, the consumer reads SQS and writes DynamoDB and S3, and GET reads DynamoDB.
- All Lambda CloudWatch log groups retain logs for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront is created.

