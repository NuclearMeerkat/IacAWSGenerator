## d06058c5-3b22-445b-801a-d11bc2182cb4

- Load is about 1 million requests and 50 GB a month, so usage is small; no VPC, NAT gateway, KMS key, or CloudFront is created, and all Lambdas run outside a VPC.
- API Gateway REST API (regional endpoint) with a single stage; POST /orders and GET /orders/{id} are Lambda proxy integrations with the necessary API Gateway invoke permissions.
- The SQS queue orders has a redrive policy with maxReceiveCount 3 pointing at orders-dlq, and the consumer Lambda's role allows sqs:ReceiveMessage, DeleteMessage, GetQueueAttributes, and ChangeMessageVisibility on orders only.
- DynamoDB table orders uses on-demand (PAY_PER_REQUEST) billing with hash key orderId as a string; the consumer role gets PutItem and the reader role gets GetItem on that table only.
- S3 bucket order-receipts is private with all public access blocked and SSE-S3 (AES256) default encryption, since no KMS key is wanted; the consumer role gets s3:PutObject on the bucket's objects only.
- Bucket names are globally unique, so the bucket is created as order-receipts with a random suffix via name_prefix or an equivalent unique name, and the consumer role is scoped to that actual bucket ARN.
- Each of the three Lambdas has its own IAM role with least-privilege inline or managed policies, and its own CloudWatch log group with 14-day retention.
- Lambda handler source is included as small Python 3.12 files so the configuration deploys; application logic is not checked by this tool.
- No custom domain, WAF, or authorizer is added because the request did not ask for one.

