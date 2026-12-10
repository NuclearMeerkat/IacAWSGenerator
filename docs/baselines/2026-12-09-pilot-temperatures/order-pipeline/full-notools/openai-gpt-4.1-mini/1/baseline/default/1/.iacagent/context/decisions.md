## 6bf783ad-4765-4f8c-8c4d-4beeda6b3c2d

- Region is eu-central-1 as requested.
- Load is about 1 million requests a month, a small public API.
- Use AWS REST API (API Gateway REST API, not HTTP API).
- Use three Python 3.12 Lambdas: one for POST /orders, one for SQS consumer, one for GET /orders/{id}.
- SQS queue orders with a dead-letter queue orders-dlq, DLQ triggers on 3 failed receives.
- DynamoDB table orders with orderId as hash key, on-demand billing.
- S3 private bucket order-receipts to store JSON receipts from SQS processing Lambda.
- Each Lambda with dedicated IAM role scoped to least privilege.
- CloudWatch logs retained for 14 days for all Lambdas.
- No VPC, NAT gateway, KMS key or CloudFront needed.
- The errors are due to wrong locations of some blocks: 'stage_name' belongs in the deployment resource which is supported, so error likely from config or Terraform version; 'event_source_mapping' is a separate resource and not a nested block within aws_lambda_function; 'public_access_block' is a separate resource 'aws_s3_bucket_public_access_block', not a nested block in aws_s3_bucket
- API Gateway REST API stage_name is valid but must be specified in aws_api_gateway_deployment resource only, not elsewhere; the existing code uses it correctly in deployment, so earlier error might be an outdated Terraform version or a misplacement not in quoted code.
- S3 bucket ACL 'acl' argument is deprecated and should be removed; access control is managed via aws_s3_bucket_public_access_block resource used correctly here.
- Event source mapping for SQS must be a separate aws_lambda_event_source_mapping resource, correctly done here; it cannot be nested under aws_lambda_function.
- The resource paths in API Gateway are defined with resource 'orders' once for POST and once incorrectly reused for GET's base path—should use one resource for '/orders' parent and one for '/orders/{id}' child.
- Integration HTTP method for GET method should be 'POST' for AWS_PROXY Lambda integration—correct as per docs; no change needed.
- Terraform version is at least 1.3.0 and AWS provider 5.x as specified in the config.
- API Gateway REST API resources must use a single /orders resource for both POST and as a parent for /orders/{id} to avoid duplication.
- Lambda event source mapping for SQS is correctly handled as separate resource.
- S3 bucket public access block and IAM policies are correctly scoped, no deprecated ACL argument used.
- CloudWatch log groups for each lambda have 14-day retention set.
- Lambda permissions for API Gateway use correct execution ARN and method-specific source ARNs.
- Assumed a default for: Adjust the API Gateway resources so that /orders is defined only once and used for both POST and as parent for /orders/{id}? Press Enter to confirm.

