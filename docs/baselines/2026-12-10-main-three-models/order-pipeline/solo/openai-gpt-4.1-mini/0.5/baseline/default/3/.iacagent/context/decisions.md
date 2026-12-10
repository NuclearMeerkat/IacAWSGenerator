## fdcd5550-f294-4bfe-b2a5-3e81876d3fb0

- eu-central-1 is the AWS region.
- Python 3.12 runtime is available for AWS Lambda.
- Lambda log retention of 14 days is set via aws_cloudwatch_log_group resource.
- SQS queue redrive policy is set to dead-letter queue after 3 receives.
- DynamoDB billing mode is PAY_PER_REQUEST (on-demand).
- S3 bucket is private with public access block all true.
- IAM roles have least privilege for their Lambda functions.

