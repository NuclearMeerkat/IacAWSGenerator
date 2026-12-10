aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted. Matters. The queues lack encryption; add `kms_master_key_id = "alias/aws/sqs"` or `kms_data_key_reuse_period_seconds` to enable AWS-managed encryption.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled. Matters. Enable `point_in_time_recovery { enabled = true }` for backups.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK. Does not matter as requirement forbids KMS key usage; AWS-managed encryption is used by default and is acceptable.

aws_lambda_function.post_orders, aws_lambda_function.consumer, aws_lambda_function.get_orders (each Lambda):
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing. Does not matter; code signing is optional and not requested.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ). Matters only for the consumer Lambda that processes SQS messages; it uses SQS event source mapping with maximum_retry_attempts=3 and DLQ on SQS, so Lambda DLQ is not required and can be omitted.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable. Does not matter; no sensitive secrets stored in environment variables.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit. Does not matter; no concurrency limits requested.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC. Does not matter; requirement forbids VPC.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda. Does not matter; tracing not requested.

aws_cloudwatch_log_group.post_orders_logs, consumer_logs, get_orders_logs:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS. Does not matter; KMS key usage forbidden.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year. Does not matter; requirement is 14 days retention, which is correctly set.

aws_api_gateway_rest_api.orders_api and related API Gateway resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway. Minor best practice; no config change needed.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API. Matters. Authorization is "NONE" on methods, which is as requested (public API).
- CKV2_AWS_53: Ensure AWS API gateway request is validated. Does not matter; no request validation requested.
- CKV_AWS_217: Ensure Create before destroy for API deployments. Minor best practice; no config change needed.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled. Does not matter; no event notifications requested.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration. Does not matter; no lifecycle requested.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled. Does not matter; not requested.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled. Does not matter; not requested.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled. Does not matter; not requested.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default. Does not matter; KMS forbidden.

Summary:  
The only attribute changes that matter for the design and requirements are:  
1. Enable SQS queue encryption (add `kms_master_key_id = "alias/aws/sqs"` to both `aws_sqs_queue.orders` and `aws_sqs_queue.orders_dlq`).  
2. Enable DynamoDB point in time recovery (`point_in_time_recovery { enabled = true }` on `aws_dynamodb_table.orders`).

No other findings require changes or do not apply due to stated requirements or design choices.

REVISE:  
aws_sqs_queue.orders kms_master_key_id  
aws_sqs_queue.orders_dlq kms_master_key_id  
aws_dynamodb_table.orders point_in_time_recovery.enabled