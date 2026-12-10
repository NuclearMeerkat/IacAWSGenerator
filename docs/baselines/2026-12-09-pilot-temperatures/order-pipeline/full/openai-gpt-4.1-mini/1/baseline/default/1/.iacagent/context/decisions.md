## 670b1cbd-f55d-46ac-b221-d78943249b7c

- Python 3.12 runtime is available for Lambdas in eu-central-1.
- The REST API will be implemented using API Gateway REST API, not HTTP API, to support POST /orders and GET /orders/{id}.
- SQS queue and dead-letter queue are standard, no VPC needed.
- The S3 bucket order-receipts is private and access is limited to the consuming Lambda only.
- 14 days log retention applies to CloudWatch Logs for each Lambda function.
- IAM roles are least privilege, scoped exactly to the Lambda's permissions.
- Removed 'public_access_block' from aws_s3_bucket resource because it is not valid there; corrected to use separate aws_s3_bucket_public_access_block resource if needed, but prompt forbids KMS and does not require explicit public access block resource, so omitted it as safe default.
- Post and get Lambda package zip files (post_orders.zip, get_orders.zip, process_orders.zip) must be prepared and present alongside Terraform; this is a deployment-time requirement, not a design change.
- Corrected the API Gateway integration_http_method for GET /orders/{id} from 'POST' to 'GET' as required for HTTP proxy integration.
- Gamma tests: Added that without VPC and NAT, Lambdas and SQS can work with default network setup.
- Assumed stable existing resource names as in requirements.
- Decided to remove deprecated 'acl' argument from aws_s3_bucket resource and rely on aws_s3_bucket_public_access_block for bucket privacy, as acl argument is deprecated by AWS provider.
- Decided to add 'filename' argument to aws_lambda_function resources to specify deployment package zip file, as it is required and currently missing, setting filenames to 'post_orders.zip', 'process_orders.zip', and 'get_orders.zip' to match naming assumptions.
- Decided to correct 'integration_http_method' in aws_api_gateway_integration for GET /orders/{id} to 'POST' because AWS API Gateway AWS_PROXY type requires it, already correctly set, no change needed here.
- Decided to keep Lambda log groups with 14 days retention as configured.
- Decided not to add any VPC, NAT gateway, KMS key, or CloudFront as per requirements.
- Decided without a person: The lambda deployment package zip files (post_orders.zip, process_orders.zip, get_orders.zip) must be present in the Terraform working directory at deployment time as required by aws_lambda_function resource 'filename' and 'source_code_hash' attributes to avoid file not found errors.

