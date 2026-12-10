## 676179c4-be3a-484b-a1d5-599f5b60064f

- Use eu-central-1 as the AWS region as requested.
- Use small usage tier for about 1 million requests per month as stated.
- Use Python 3.12 runtime for all Lambdas as requested.
- Use REST API Gateway with POST /orders and GET /orders/{id} endpoints as requested.
- Use three separate Lambdas: one for POST /orders to send to SQS, one to consume SQS and write to DynamoDB and S3, and one for GET /orders/{id} to read from DynamoDB.
- Use SQS queue named orders with a dead-letter queue named orders-dlq, with maxReceiveCount 3 for DLQ.
- Use DynamoDB table named orders with hash key orderId and on-demand billing.
- Use private S3 bucket named order-receipts to store JSON receipts.
- Each Lambda has its own IAM role scoped with least privilege.
- Keep Lambda logs for 14 days.
- Do not create a VPC, NAT gateway, KMS key, or CloudFront as requested.
- Use eu-central-1 as AWS region as requested.
- Use small usage tier for about 1 million requests a month.
- Use three separate Lambdas: one for POST /orders sending to SQS, one consuming SQS to write to DynamoDB and S3, and one for GET /orders/{id} reading from DynamoDB.
- Use SQS queue orders with dead-letter queue orders-dlq, maxReceiveCount 3 for DLQ.
- Use DynamoDB table orders with hash key orderId and on-demand billing.
- Use private S3 bucket order-receipts for JSON receipts with public access blocked.
- Each Lambda has its own IAM role with least privilege permissions.
- Replace all references to undeclared variable 'aws_region' with hardcoded region 'eu-central-1' or use provider region interpolation.
- Remove the unsupported 'public_access_block' block from the S3 bucket resource and replace it with 'aws_s3_bucket_public_access_block' resource to block public access.
- Remove unsupported 'stage_name' argument from 'aws_api_gateway_deployment' and instead create a separate 'aws_api_gateway_stage' resource for the deployment stage 'prod', linking it properly to the deployment and REST API.
- Replaced deprecated 'acl' argument in aws_s3_bucket resource with aws_s3_bucket_acl resource to set bucket ACL to private as required.

