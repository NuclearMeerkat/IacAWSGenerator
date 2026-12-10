## 5ab5703f-2c61-4f81-af52-ddbf79dc0de6

- Region is eu-central-1 as requested.
- Load is about 1 million requests a month, so usage is 'small'.
- REST API Gateway is used, not HTTP API.
- Three Python 3.12 Lambdas: one for POST /orders, one for consuming SQS and writing to DynamoDB and S3, one for GET /orders/{id}.
- SQS queue 'orders' with dead-letter queue 'orders-dlq' with maxReceiveCount 3.
- DynamoDB table 'orders' with hash key orderId and on-demand billing.
- Private S3 bucket 'order-receipts' for JSON receipts.
- Each Lambda has its own IAM role with least privilege.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront.
- The Terraform code incorrectly uses undeclared variable 'region' in IAM policies for CloudWatch logs; this should be replaced with the fixed region 'eu-central-1'.
- The S3 bucket resource uses deprecated 'acl' argument; it should be removed and replaced with aws_s3_bucket_acl resource if needed.
- The aws_api_gateway_deployment resource uses unsupported argument 'stage_name'; the stage should be created with aws_api_gateway_stage resource instead.
- The aws_api_gateway_deployment resource incorrectly uses the unsupported argument 'stage_name'. Instead, a separate aws_api_gateway_stage resource should be created to define the deployment stage 'prod'.
- The region is fixed to eu-central-1 in all IAM policies and resource ARNs.
- No VPC, NAT gateway, KMS key, or CloudFront is included as requested.
- The S3 bucket is private with public access blocked, and no deprecated 'acl' argument is used.

