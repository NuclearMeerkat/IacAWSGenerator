The monthly cost includes always-charged resources like the REST API Gateway (about $3.50 per million requests in eu-central-1), the SQS queues (orders and orders-dlq, charged per million requests and data retention), the DynamoDB on-demand table (charged per read/write request units and data storage), and the S3 bucket (charged for storage and PUT requests). Each Lambda function incurs charges based on invocation count and execution duration; here, 1 million requests monthly spread across three Lambdas means Lambda costs scale with usage. CloudWatch Logs for three Lambdas with 14-day retention incur charges based on data ingestion and storage. The dead-letter queue adds minor additional SQS costs when messages fail. The biggest cost driver at the expected load is likely the DynamoDB writes from the consumer Lambda, as each order is stored there and triggers S3 PUTs for receipts, plus API Gateway requests. Lambda invocations for GET and POST scale with requests but are generally cheaper than DynamoDB and API Gateway at this scale. Overall, expect the bill to be dominated by DynamoDB on-demand writes, API Gateway request charges, and Lambda executions.

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted
  - Matters: Yes, SQS queues should be encrypted. The configuration lacks `kms_master_key_id` or `kms_data_key_reuse_period_seconds`.
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  - Does not apply to SQS queues.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  - Does not apply to SQS queues.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled
  - Matters: Yes, PITR is important for data safety. This is missing.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK
  - Does not apply because the requirement forbids adding a KMS key. Default AWS-managed encryption is used, which is acceptable here.

aws_lambda_function.post_orders_lambda, consumer_lambda, get_orders_lambda (each):
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing
  - Does not matter for this design; code-signing is optional and not requested.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)
  - Matters: The design uses SQS DLQ only for the queue, not for Lambdas. No DLQ configured on Lambdas. This is a design choice.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable
  - Does not matter; no sensitive secrets are stored in environment variables.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit
  - Does not matter; no such limit requested.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC
  - Does not matter; explicitly forbidden.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda
  - Does not matter; not requested.
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS
  - Does not matter; KMS encryption for logs is not requested.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year
  - Does not matter; retention of 14 days is explicitly requested.

aws_cloudwatch_log_group for each Lambda:
- CKV_AWS_158 (KMS encryption)
  - Does not matter; no KMS requested.
- CKV_AWS_338 (Retention at least 1 year)
  - Does not matter; 14 days retention requested.

aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway
  - Matters; best practice, but no attribute change needed here.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API
  - Matters; API Gateway methods have authorization NONE, which is per design for public shop.
- CKV_AWS_217: Ensure Create before destroy for API deployments
  - Matters; best practice, but no attribute change needed here.
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled
  - Matters; not configured.
- CKV_AWS_120: Ensure API Gateway caching is enabled
  - Does not matter; caching not requested.
- CKV_AWS_73: Ensure API Gateway has X-Ray Tracing enabled
  - Does not matter; tracing not requested.
- CKV2_AWS_4: Ensure API Gateway stage has logging level defined as appropriate
  - Matters; no logging level defined.
- CKV2_AWS_51: Ensure AWS API Gateway endpoints uses client certificate authentication
  - Does not matter; not requested.
- CKV2_AWS_29: Ensure public API gateway are protected by WAF
  - Does not matter; not requested.
- CKV2_AWS_53: Ensure AWS API gateway request is validated (on POST and GET)
  - Matters; no request validation configured.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  - Does not matter; no event notifications required.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  - Does not matter; no lifecycle required.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled
  - Matters; access logging is not configured.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled
  - Does not matter; not requested.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled
  - Does not matter; not requested.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default
  - Does not matter; KMS encryption forbidden.

REVISE: aws_sqs_queue.orders and aws_sqs_queue.orders_dlq attribute kms_master_key_id to enable encryption of SQS queues.