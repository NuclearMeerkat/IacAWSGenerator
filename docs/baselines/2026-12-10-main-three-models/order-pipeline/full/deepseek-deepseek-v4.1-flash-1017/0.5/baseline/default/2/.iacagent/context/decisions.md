## dbc9e773-7a9f-4279-8ee0-feaa6b879231

- Load is about 1 million requests and 50 GB a month, so usage is small.
- One region (eu-central-1) for everything; no VPC, NAT gateway, KMS key, or CloudFront, as requested.
- API Gateway REST API with Lambda proxy integrations: POST /orders to the ingest function, GET /orders/{id} to the read function.
- The orders queue uses a redrive policy with maxReceiveCount 3 pointing at orders-dlq, so a message moves to the DLQ after its third failed receive.
- DynamoDB table orders uses on-demand billing with hash key orderId only; no sort key was requested.
- The S3 bucket order-receipts is private (public access blocked, ACLs disabled, SSE-S3 encryption) and its name is made unique with an account/region suffix if the plain name is taken.
- Each Lambda gets its own IAM role: ingest may send to orders, consumer may receive/delete from orders and write to DynamoDB and S3, read function may only read the DynamoDB table.
- All three Lambda log groups use 14-day retention.
- Python 3.12 runtime for all three functions; handler source is written alongside the infrastructure so the configuration can deploy.

