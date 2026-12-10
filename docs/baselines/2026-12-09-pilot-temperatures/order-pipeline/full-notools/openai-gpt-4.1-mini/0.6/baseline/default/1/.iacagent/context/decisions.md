## 766f009d-84ea-4763-a931-b768e58c3692

- Use eu-central-1 as the region.
- Use small usage tier for about 1 million requests a month.
- Use Python 3.12 for all Lambdas.
- Use REST API Gateway with POST /orders and GET /orders/{id}.
- POST /orders Lambda sends messages to an SQS queue named orders.
- A second Lambda consumes the orders queue, writes to a DynamoDB table named orders with on-demand billing and hash key orderId, and stores JSON receipts in a private S3 bucket named order-receipts.
- Dead-letter queue orders-dlq for messages failing 3 times on the consumer Lambda.
- GET /orders/{id} Lambda reads from DynamoDB table orders.
- Each Lambda has its own IAM role with least privilege.
- Lambda logs retained for 14 days.
- No VPC, NAT gateway, KMS key, or CloudFront used.
- The configuration has references to an undeclared input variable 'region', which should be replaced by the fixed region 'eu-central-1' as per requirements.
- The 'public_access_block' block is used inside aws_s3_bucket resource, but it is not supported there; it should be replaced with a separate aws_s3_bucket_public_access_block resource to block public access.
- The aws_api_gateway_deployment resource has an unsupported 'stage_name' argument; this should be removed, and a separate aws_api_gateway_stage resource created to define the stage 'prod'.
- Replaced deprecated 'acl' argument in aws_s3_bucket with aws_s3_bucket_acl resource for private ACL on order-receipts bucket.
- Removed unsupported 'stage_name' argument from aws_api_gateway_deployment and added separate aws_api_gateway_stage resource named 'prod' for deployment stage.

