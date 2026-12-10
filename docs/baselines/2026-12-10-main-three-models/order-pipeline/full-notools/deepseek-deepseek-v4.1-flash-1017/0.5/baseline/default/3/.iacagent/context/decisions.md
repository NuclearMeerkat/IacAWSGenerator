## d87cf182-0779-4e92-a323-2327068a8790

- REST API is deployed as a REGIONAL endpoint; no CloudFront distribution or edge-optimized endpoint is created.
- Order payloads are passed through as JSON; POST /orders returns the generated orderId and enqueue result, GET /orders/{id} returns the stored item or 404.
- The consumer Lambda reads SQS records in batch, writes the order item to DynamoDB with orderId as hash key, then writes a JSON receipt object to the order-receipts bucket keyed by orderId before the message is deleted.
- Lambda handler source is included as placeholder Python 3.12 code and packaged as a ZIP per function; application logic inside it is not verified.
- Each Lambda gets its own IAM role: producer can send to the orders queue only, consumer can receive/delete from orders queue, write to DynamoDB and put objects in the receipts bucket, reader can GetItem on the table only.
- The dead-letter queue uses a redrive policy on the orders queue with maxReceiveCount 3, plus an SQS-managed SSE setting (no customer KMS key).
- DynamoDB is on-demand billing, and point-in-time recovery and deletion protection are left off to keep it minimal.
- The S3 bucket blocks all public access, enforces bucket owner ownership, and uses SSE-S3 encryption; no KMS key is created.
- Log groups are created per Lambda with 14-day retention and the functions are wired to them.
- No VPC, NAT gateway, KMS key, or CloudFront is created.
- Load is about 1 million requests and 50 GB a month, the small tier.

