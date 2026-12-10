## a4e87ce9-73f8-4178-9216-ddc01ca529bf

- AWS provider pinned to >= 5.0.0
- Default tags include Project
- Lambdas use Python 3.12 runtime
- SQS queue uses standard queue type
- SQS DLQ configured with maxReceiveCount=3
- DynamoDB table uses on-demand billing and hash key orderId
- S3 bucket is private with all public access blocks enabled
- Each Lambda has an IAM role with least privilege
- Lambda logs retention set to 14 days
- No VPC or NAT gateway added
- REST API Gateway with POST /orders and GET /orders/{id}
- SQS event source mapping for consumer Lambda

