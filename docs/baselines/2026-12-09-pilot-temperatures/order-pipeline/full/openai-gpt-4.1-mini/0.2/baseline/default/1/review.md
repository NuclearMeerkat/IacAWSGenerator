The monthly cost includes always-charged resources like the SQS queues (orders and orders-dlq), DynamoDB table with on-demand billing (charged per read/write), the private S3 bucket storing receipts (charged by storage size), and CloudWatch Log Groups for the three Lambdas with 14-day retention. The REST API Gateway is charged per million requests and data transfer. Lambda costs depend on invocation count, duration, and memory size; here, about 1 million requests per month split among three Lambdas will drive Lambda and API Gateway charges. The DynamoDB cost depends on the number of writes (from the consumer Lambda) and reads (from the GET Lambda). S3 costs depend on the volume of stored receipts and PUT requests from the consumer Lambda. The biggest bill drivers at this load are likely the API Gateway requests, Lambda invocations, and DynamoDB on-demand usage. The SQS queues incur minimal fixed costs. IAM roles and policies do not add cost. This estimate assumes typical Lambda memory and execution times; actual costs may vary.

Findings grouped by resource:

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted
  - Matters: Yes, because the queue holds order messages which may contain sensitive data.
  - The queues lack encryption configuration (e.g., kms_master_key_id).

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled
  - Matters: Yes, for data durability and recovery.
  - The table does not have point_in_time_recovery enabled.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK
  - Matters: No, the requirement forbids adding a KMS key, so default AWS-managed encryption is acceptable.

aws_lambda_function.post_orders, aws_lambda_function.consumer, aws_lambda_function.get_orders:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing
  - Matters: No, code-signing is not required by the design.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)
  - Matters: Yes, for the consumer Lambda that processes SQS messages, but not explicitly required for the others.
  - None of the Lambdas have a DLQ configured.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable
  - Matters: No, environment variables do not contain secrets or sensitive info per design.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit
  - Matters: No, concurrency limits are not specified in the requirements.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC
  - Matters: No, the design explicitly forbids adding a VPC.

aws_cloudwatch_log_group.post_orders_log_group, consumer_log_group, get_orders_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS
  - Matters: No, KMS keys are forbidden.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year
  - Matters: No, design requires 14 days retention only.

aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway
  - Matters: No direct config change needed if Terraform handles it.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API
  - Matters: No, the API is public and authorization is NONE as per design.
- CKV_AWS_217: Ensure Create before destroy for API deployments
  - Matters: No direct config change needed if Terraform handles it.
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled
  - Matters: No, not required by design.
- CKV_AWS_120: Ensure API Gateway caching is enabled
  - Matters: No, not required by design.
- CKV_AWS_73: Ensure API Gateway has X-Ray Tracing enabled
  - Matters: No, tracing mode is PassThrough which is acceptable.
- CKV2_AWS_4: Ensure API Gateway stage have logging level defined as appropriate
  - Matters: No, not required by design.
- CKV2_AWS_51: Ensure AWS API Gateway endpoints uses client certificate authentication
  - Matters: No, not required by design.
- CKV2_AWS_29: Ensure public API gateway are protected by WAF
  - Matters: No, not required by design.
- CKV2_AWS_53: Ensure AWS API gateway request is validated
  - Matters: No, not required by design.

aws_s3_bucket.order_receipts and aws_s3_bucket_acl.order_receipts_acl:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  - Matters: No, not required by design.
- CKV2_AWS_6: Ensure that S3 bucket has a Public Access block
  - Matters: Yes, bucket must be private, but no explicit public access block resource is configured.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  - Matters: No, not required by design.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled
  - Matters: No, not required by design.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled
  - Matters: No, not required by design.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled
  - Matters: No, not required by design.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default
  - Matters: No, KMS keys are forbidden.

Summary of actionable findings that matter and can be fixed by attribute changes:

1. SQS queues "orders" and "orders-dlq" lack encryption. Adding "kms_master_key_id = "alias/aws/sqs"" enables AWS-managed encryption.

2. DynamoDB table "orders" lacks point_in_time_recovery. Add "point_in_time_recovery { enabled = true }".

3. Lambdas lack Dead Letter Queue configuration. The consumer Lambda processes SQS and should have a DLQ configured. The design only specifies DLQ for the SQS queue, not for Lambdas. So this finding does not apply for post_orders and get_orders Lambdas. For consumer Lambda, DLQ is not explicitly required by design, so this finding can be ignored.

4. S3 bucket "order-receipts" lacks a public access block configuration. Adding "aws_s3_bucket_public_access_block" resource with block_public_acls, block_public_policy, ignore_public_acls, restrict_public_buckets all true would fix this.

No other attribute changes are needed or possible without violating design constraints.

REVISE: aws_sqs_queue.orders kms_master_key_id  
REVISE: aws_sqs_queue.orders_dlq kms_master_key_id  
REVISE: aws_dynamodb_table.orders point_in_time_recovery  
Add resource aws_s3_bucket_public_access_block for order_receipts bucket to block public access.