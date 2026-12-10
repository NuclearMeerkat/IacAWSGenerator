## 40f8ef22-50fa-4f73-93a5-c4c99dd763d7

- Use the stated load tier: about 1 million requests per month.
- Create the REST API in eu-central-1 with a regional endpoint and a single deployment stage.
- Use the exact named resources from the request: SQS queues orders and orders-dlq, DynamoDB table orders, and private S3 bucket order-receipts.
- Configure the SQS redrive policy with maxReceiveCount 3 so failed messages move to orders-dlq after three receives.
- Use the default SQS event source mapping batch size for the consumer Lambda.
- Each Lambda gets a dedicated least-privilege IAM role plus the basic CloudWatch Logs permissions needed for its own log group.
- Create explicit CloudWatch log groups for all three Lambdas with 14-day retention.
- No VPC, NAT gateway, KMS key, or CloudFront distribution is created.
- Minimal Python 3.12 handler source and packaging are included so the Lambda functions can deploy; application logic is not checked.
- The validate failure is a configuration defect, not a plan defect: the aws_lambda_function logging_config blocks omit the required log_format argument. The plan stays as written; the developer adds log_format (and keeps log_group) on the next attempt.

