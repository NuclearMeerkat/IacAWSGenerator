There are no resources in this configuration that incur a standing charge; everything is billed entirely based on usage. The API Gateway REST API, Lambda functions, SQS queues, DynamoDB table, S3 bucket, and CloudWatch Logs only cost money when they process requests, execute code, store data, or ingest logs. At a load of 1 million requests per month, the API Gateway will be the largest driver of your bill, costing an estimated $3.50 per month. The costs for Lambda compute, SQS messages, DynamoDB on-demand requests, and S3 storage will be negligible at this scale and may fall entirely within the AWS Free Tier.

REVISE: aws_dynamodb_table.orders point_in_time_recovery
REVISE: aws_sqs_queue.orders sqs_managed_sse_enabled
REVISE: aws_sqs_queue.orders_dlq sqs_managed_sse_enabled
REVISE: aws_api_gateway_deployment.api lifecycle

**aws_dynamodb_table.orders**
- Point in time recovery (CKV_AWS_28): Matters for data protection, enable it.
- KMS CMK encryption (CKV_AWS_119): Does not apply, you specified no KMS keys.

**aws_sqs_queue.orders / aws_sqs_queue.orders_dlq**
- Encryption (CKV_AWS_27): Matters, can be enabled using SQS-managed server-side encryption (`sqs_managed_sse_enabled`) without a KMS key.

**aws_cloudwatch_log_group (all)**
- KMS encryption (CKV_AWS_158): Does not apply, you specified no KMS keys.
- 1-year retention (CKV_AWS_338): Does not apply, you specified 14-day retention.

**aws_lambda_function (all)**
- Code-signing (CKV_AWS_272): Does not apply, not requested for this design.
- DLQ (CKV_AWS_116): Does not apply, the SQS queue handles dead letters, not the function itself.
- Concurrency limit (CKV_AWS_115): Does not apply, not required for this design.
- VPC (CKV_AWS_117): Does not apply, you explicitly excluded a VPC.
- X-Ray tracing (CKV_AWS_50): Does not apply, not requested.

**aws_api_gateway_rest_api.api**
- Create before destroy (CKV_AWS_237): Best practice for Terraform state, but not strictly required by the design.

**aws_api_gateway_method (post_orders / get_orders)**
- Open access (CKV_AWS_59): Does not apply, this is a public web shop API.
- Request validation (CKV2_AWS_53): Does not apply, not required for this design.

**aws_api_gateway_deployment.api**
- Create before destroy (CKV_AWS_217): Matters for zero-downtime updates, add a lifecycle block.

**aws_api_gateway_stage.api**
- Access logging / logging level (CKV_AWS_76, CKV2_AWS_4): Does not apply, not requested.
- Caching (CKV_AWS_120): Does not apply, not requested.
- X-Ray tracing (CKV_AWS_73): Does not apply, not requested.
- Client certificate authentication (CKV2_AWS_51): Does not apply, not requested.
- WAF (CKV2_AWS_29): Does not apply, not requested.

**aws_s3_bucket.order_receipts**
- Event notifications (CKV2_AWS_62): Does not apply, not requested.
- Access logging (CKV_AWS_18): Does not apply, not requested.
- Cross-region replication (CKV_AWS_144): Does not apply, not requested.
- Versioning (CKV_AWS_21): Does not apply, not requested.
- KMS encryption (CKV_AWS_145): Does not apply, you specified no KMS keys.
- Lifecycle configuration (CKV2_AWS_61): Does not apply, not requested.