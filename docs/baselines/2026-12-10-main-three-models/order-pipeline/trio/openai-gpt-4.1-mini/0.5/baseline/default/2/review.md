SQS Queues (orders and orders-dlq):
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted — Matters, the queues lack encryption attribute (KMS-managed encryption is default for SQS but explicit encryption attribute is recommended).

DynamoDB Table (orders):
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled — Matters, no point_in_time_recovery block present.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK — Does not matter, design disallows KMS keys.

Lambda Functions (post_orders, consume_orders, get_orders):
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing — Does not matter, code signing not required here.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ) — Matters, no dead_letter_config set on Lambdas; adding DLQ is best practice for async failures but not mandatory for sync (POST and GET are sync, consume_orders is event source).
- CKV_AWS_173: Check encryption settings for Lambda environmental variable — Does not matter, no sensitive secrets in env vars.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit — Does not matter, concurrency limit optional.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC — Does not matter, design forbids VPC.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda — Does not matter, tracing optional.

CloudWatch Log Groups (post_orders_logs, consume_orders_logs, get_orders_logs):
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS — Does not matter, design forbids KMS keys.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year — Does not matter, design requires 14 days retention.

API Gateway:
- CKV_AWS_237: Ensure Create before destroy for API Gateway — Does not matter, lifecycle not specified but harmless here.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API — Does not matter, authorization is NONE by design for public REST API.
- CKV2_AWS_53: Ensure AWS API gateway request is validated — Does not matter, no request validation required by design.

S3 Bucket (order_receipts):
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled — Does not matter, no event notifications required.
- CKV2_AWS_6: Ensure that S3 bucket has a Public Access block — Matters, block_public_access is set.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration — Does not matter, no lifecycle required.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled — Does not matter, no access logging required.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled — Does not matter, no replication required.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled — Does not matter, no versioning required.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default — Does not matter, design forbids KMS keys.

REVISE: aws_sqs_queue.orders and aws_sqs_queue.orders_dlq - add attribute `kms_master_key_id = "alias/aws/sqs"` to enable SQS-managed encryption.  
REVISE: aws_dynamodb_table.orders - add block:
```
point_in_time_recovery {
  enabled = true
}
```
to enable PITR backups.