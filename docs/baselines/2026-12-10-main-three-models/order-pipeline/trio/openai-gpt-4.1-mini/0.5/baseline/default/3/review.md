Findings grouped by resource:

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted
  Matters: Yes, the queues should have server-side encryption enabled.
  Fix: Add `kms_master_key_id = "alias/aws/sqs"` or enable SSE for the queues.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled
  Matters: Yes, to protect data loss.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK
  Matters: No, design forbids KMS key and table holds sensitive order data, so default AWS owned key encryption is enough.

aws_lambda_function.post_orders, aws_lambda_function.process_orders, aws_lambda_function.get_orders:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing
  Matters: No, not required by design.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)
  Matters: Yes, especially for process_orders which processes SQS messages; post_orders and get_orders could also benefit.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable
  Matters: No, environment variables are not encrypted with KMS and no KMS key allowed.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit
  Matters: No, concurrency limit is not specified or required.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC
  Matters: No, design forbids VPC.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda
  Matters: No, not requested.

aws_cloudwatch_log_group.post_orders_logs, process_orders_logs, get_orders_logs:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS
  Matters: No, no KMS key allowed.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year
  Matters: No, design requires 14 days retention only.

aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway
  Matters: No, Terraform default behavior is acceptable.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API
  Matters: No, authorization is set to NONE by design (public API).
- CKV2_AWS_53: Ensure AWS API gateway request is validated
  Matters: Yes, request validation is missing for POST /orders and GET /orders/{id}.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  Matters: No, not required.
- CKV2_AWS_6: Ensure that S3 bucket has a Public Access block
  Matters: Yes, already set correctly.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  Matters: No, not required.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled
  Matters: No, not requested.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default
  Matters: No, KMS keys are forbidden.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled
  Matters: No, not requested.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled
  Matters: No, not requested.

Summary of matters and fixes:

- SQS queues orders and orders-dlq need SSE enabled.
- DynamoDB table orders needs point-in-time recovery enabled.
- Lambdas should have DLQ configured (especially process_orders).
- API Gateway methods need request validation.

REVISE:  
aws_sqs_queue.orders and aws_sqs_queue.orders_dlq: add `kms_master_key_id = "alias/aws/sqs"`  
aws_dynamodb_table.orders: add `point_in_time_recovery { enabled = true }`  
aws_lambda_function.process_orders (and optionally post_orders, get_orders): add DLQ configuration (e.g., dead_letter_config with target_arn)  
aws_api_gateway_method.post_orders_method and get_orders_method: add `request_validator_id` and define request validation to ensure input is validated.