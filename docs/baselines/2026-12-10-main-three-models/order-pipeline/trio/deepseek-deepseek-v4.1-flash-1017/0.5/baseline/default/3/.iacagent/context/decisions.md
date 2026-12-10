## b150e03c-c3b1-4518-b106-e2baedd1259d

- One region (eu-central-1) for everything; no VPC, NAT gateway, KMS key, or CloudFront, as requested.
- Load is about 1 million requests a month, so the design is priced at the small tier.
- API Gateway is REST (regional endpoint) with Lambda proxy integrations on POST /orders and GET /orders/{id}, deployed to a single stage.
- The orders queue and orders-dlq are standard SQS queues; orders has a redrive policy with maxReceiveCount 3 so a message moves to orders-dlq after three failed receives.
- The consumer Lambda is wired to the orders queue with an SQS event source mapping and is given only receive/delete plus the DynamoDB and S3 permissions it needs.
- DynamoDB table orders uses on-demand billing with hash key orderId only; no sort key or GSI was requested.
- The order-receipts bucket is private via S3 public access block and bucket-owner-enforced ownership, encrypted with SSE-S3 (not KMS).
- Each Lambda gets its own IAM role scoped to its own actions and resources: producer sends to orders, consumer reads orders and writes to DynamoDB and S3, reader reads DynamoDB.
- Each Lambda's CloudWatch log group is created explicitly with 14-day retention.
- Lambda handler source is minimal placeholder code that satisfies the configuration; application logic is not checked by this tool.

