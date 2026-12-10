## e5c2eb9e-4068-46b6-8389-e579570ba684

- Region eu-central-1 and a single 'prod' API Gateway stage.
- Project tag value 'order-backend' set in provider default_tags.
- Lambda memory 256 MB; timeouts 10s for POST/GET and 30s for the SQS consumer.
- S3 bucket is named literally 'order-receipts' and receipts are stored as <orderId>.json.
- POST /orders generates the orderId (UUID) and returns 202 with it; the consumer writes the full order JSON to DynamoDB and S3.
- Lambda log groups are created explicitly so retention of 14 days applies.
- No VPC, NAT gateway, KMS key, or CloudFront, as requested.

