Findings grouped by resource with relevance:

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted
  - Matters: Yes, SQS queues should have encryption enabled for data at rest.
  - Current config: No encryption specified (default is unencrypted).
  - Suggestion: Add `kms_master_key_id = "alias/aws/sqs"` to enable AWS-managed encryption.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled
  - Matters: Yes, for data durability and recovery.
  - Suggestion: Add `point_in_time_recovery { enabled = true }`.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK
  - Matters: No, requirement states no KMS key, so default AWS encryption is acceptable here.

aws_lambda_function.post_orders, process_orders, get_orders:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing
  - Matters: No, code-signing is optional and not requested.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)
  - Matters: Yes for process_orders (which consumes SQS), less so for others.
  - Suggestion: Add `dead_letter_config` with DLQ ARN to process_orders Lambda.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable
  - Matters: No, no sensitive env vars or KMS keys allowed.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit
  - Matters: No, not requested.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC
  - Matters: No, explicitly disallowed.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda
  - Matters: No, not requested.

aws_cloudwatch_log_group.post_orders_logs, process_orders_logs, get_orders_logs:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS
  - Matters: No, no KMS keys allowed.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year
  - Matters: No, 14 days retention is per requirement.
  
aws_api_gateway_rest_api.orders_api and related:
- CKV_AWS_237: Ensure Create before destroy for API Gateway
  - Matters: No, Terraform default behavior is fine.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API
  - Matters: No, authorization is NONE as requested.
- CKV_AWS_217: Ensure Create before destroy for API deployments
  - Matters: No.
- CKV2_AWS_53: Ensure AWS API gateway request is validated
  - Matters: No, not requested.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  - Matters: No, no event notifications requested.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  - Matters: No, not requested.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default
  - Matters: No, KMS keys disallowed; AES256 is used.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled
  - Matters: No, versioning explicitly disabled.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled
  - Matters: No, not requested.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled
  - Matters: No, not requested.

Summary:
- SQS queues lack encryption: add AWS-managed encryption.
- DynamoDB lacks point-in-time recovery: enable it.
- Lambdas lack DLQ config: add DLQ only to process_orders Lambda.
- Other findings do not apply or are explicitly disallowed by requirements.

REVISE:  
aws_sqs_queue.orders - add `kms_master_key_id = "alias/aws/sqs"`  
aws_sqs_queue.orders_dlq - add `kms_master_key_id = "alias/aws/sqs"`  
aws_dynamodb_table.orders - add block:
```
point_in_time_recovery {
  enabled = true
}
```
aws_lambda_function.process_orders - add block:
```
dead_letter_config {
  target_arn = aws_sqs_queue.orders_dlq.arn
}
```