## 4c3e82c3-4f87-4c32-986d-bd0eabbf5249

- AWS provider pinned to >= 5.0.0 and region eu-central-1
- Project tag set in provider default_tags; Name tags only on taggable resources
- S3 bucket is named literally order-receipts and uses SSE-S3 (AES256), no KMS key
- DynamoDB stores orderId plus the order payload as an item attribute
- Receipts are written to s3://order-receipts/receipts/<orderId>.json
- SQS consumer uses a standard event source mapping with batch size 10 and default visibility timeout
- API Gateway REST API is REGIONAL with a single prod stage
- Lambda log groups are created explicitly with 14-day retention and AWSLambdaBasicExecutionRole attached
- No VPC, NAT gateway, KMS key, or CloudFront is created

