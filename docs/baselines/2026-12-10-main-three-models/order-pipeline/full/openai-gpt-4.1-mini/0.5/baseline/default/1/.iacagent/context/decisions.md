## c679fc4f-15d0-43cb-bfe3-706de0a8478d

- Python 3.12 runtime is available for Lambda.
- On-demand billing mode is used for DynamoDB as requested.
- S3 bucket 'order-receipts' is private with no public access.
- Lambda logs retention set to 14 days for all three functions.
- Dead-letter queue configured to receive messages after 3 failed receives.
- The missing Lambda deployment package files (post_orders.zip, consumer.zip, get_orders.zip) must be provided for Terraform to succeed.
- The block 'public_access_block_configuration' in the S3 bucket is invalid and should be replaced with 'public_access_block' block as per AWS provider schema.
- The Terraform plan fails because the Lambda deployment package files (post_orders.zip, consumer.zip, get_orders.zip) are missing and must be provided in the working directory for filebase64sha256 to succeed.
- The S3 public access block is correctly configured using aws_s3_bucket_public_access_block resource, which is valid as per AWS provider schema.
- All other resources and permissions are defined as requested and match the requirements.
- The Lambda deployment package files (post_orders.zip, consumer.zip, get_orders.zip) are missing and must be provided for deployment to succeed.

