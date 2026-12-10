## 519ec3d1-9235-4947-bada-ba650b56ae22

- AWS provider pinned to version >= 5.0.0.
- Project tag set to 'order-backend'.
- Lambdas use Python 3.12 runtime.
- SQS queues have DLQ configured with maxReceiveCount = 3.
- DynamoDB table uses on-demand billing and has orderId as hash key.
- S3 bucket is private with public access block enabled.
- CloudWatch log groups for each Lambda with retention of 14 days.
- No VPC or NAT gateway added.
- No KMS key or CloudFront configured.

