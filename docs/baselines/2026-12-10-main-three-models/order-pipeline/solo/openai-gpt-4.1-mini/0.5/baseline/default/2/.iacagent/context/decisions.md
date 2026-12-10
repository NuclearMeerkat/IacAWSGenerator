## a2dd79ea-47b9-4147-93f5-1828c2ce2542

- Python 3.12 runtime is available in AWS Lambda.
- Lambda function source code files will be created as handler.py for each Lambda in separate folders.
- The SQS queue redrive policy is configured for 3 maxReceiveCount.
- The REST API uses aws_api_gateway_rest_api with resources and methods for /orders and /orders/{id}.
- Each Lambda function has a separate IAM role with least privilege permissions for its tasks.
- Lambda log retention is set to 14 days.
- The S3 bucket is private with public access block enabled on all four settings.

