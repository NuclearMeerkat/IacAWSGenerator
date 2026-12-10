The monthly cost includes always-charged resources like the SQS queues (orders and orders-dlq), DynamoDB table (on-demand billing), S3 bucket storage, API Gateway REST API (base charge plus per million requests), and CloudWatch Log Groups for the three Lambdas with 14-day retention. The Lambdas themselves cost only with invocation and compute time, which will scale with about 1 million requests monthly (POST triggers two Lambdas per order, GET triggers one Lambda per read). The dead-letter queue adds minimal cost from storage of failed messages. The highest bill impact will be from API Gateway requests and Lambda invocations, followed by DynamoDB on-demand read/write capacity and S3 storage of receipts. SQS costs depend on message volume but are usually low. The IAM roles and policies do not incur charges. Overall, expect the API Gateway request and Lambda invocation costs to dominate at the stated load.

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted — Matters, queues are not encrypted; but no KMS keys allowed, so can't fix with CMK; default SSE-SQS encryption is automatic if no CMK specified, but not explicit here. Could add `kms_master_key_id = "alias/aws/sqs"` for default encryption. This matters.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled — Matters, PITR is off; enabling PITR is recommended for order data.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK — Does not apply, requirement forbids KMS keys.
  
aws_lambda_function.post_orders, aws_lambda_function.orders_consumer, aws_lambda_function.get_order (each):
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing — Does not matter, no code-signing requirement.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ) — Matters: no DLQ configured; adding DLQ is recommended to handle failed async invocations.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable — Does not matter, environment variables hold no secrets.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit — Does not matter, no concurrency limit required.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC — Does not apply, requirement forbids VPC.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda — Does not matter, no tracing required.

aws_cloudwatch_log_group.post_orders_log_group, orders_consumer_log_group, get_order_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS — Does not apply, no KMS key allowed.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year — Does not apply, logs retention required is 14 days only.

aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway — Does not matter, no destroy/create cycle shown.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API — Does not matter, authorization is NONE by requirement.
- CKV_AWS_217: Ensure Create before destroy for API deployments — Does not matter.
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled — Does not matter, no logging required.
- CKV_AWS_120: Ensure API Gateway caching is enabled — Does not matter, no caching required.
- CKV_AWS_73: Ensure API Gateway has X-Ray Tracing enabled — Does not matter.
- CKV2_AWS_4: Ensure API Gateway stage have logging level defined as appropriate — Does not matter.
- CKV2_AWS_51: Ensure AWS API Gateway endpoints uses client certificate authentication — Does not matter.
- CKV2_AWS_29: Ensure public API gateway are protected by WAF — Does not matter.
- CKV2_AWS_53: Ensure AWS API gateway request is validated — Does not matter, no validation required.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled — Does not matter, no event notifications required.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled — Does not matter, no versioning required.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default — Does not apply, no KMS key allowed.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration — Does not matter, no lifecycle required.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled — Does not matter.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled — Does not matter.

REVISE: aws_dynamodb_table.orders point_in_time_recovery.enabled = true