The monthly cost includes API Gateway REST API charges, which bill per million requests and data transfer (estimate ~ $3.50 for 1M requests in eu-central-1). The three Lambdas incur charges based on invocation count and execution duration; 1 million POST requests plus the corresponding SQS consumer and GET requests will drive most Lambda costs. The SQS queues (orders and dead-letter) have a small monthly charge for queue storage and per-request cost only with use; the dead-letter queue adds minor cost if messages fail. DynamoDB on-demand billing charges per read/write request and storage, with writes from the consumer Lambda and reads from GET Lambda dominating costs. The private S3 bucket incurs storage and PUT request costs for receipts, proportional to order volume. CloudWatch Logs for each Lambda incur charges for data ingestion and storage, with 14-day retention limiting storage costs. IAM roles and policies have no cost. Overall, the largest cost drivers are API Gateway requests, Lambda invocations/duration, DynamoDB on-demand usage, and S3 PUT requests for receipts.

aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted. Matters: Yes, but KMS keys are disallowed by design, so cannot enable SSE-KMS. Default SQS encryption with AWS-managed keys is automatic and acceptable here. No change needed.
aws_sqs_queue.orders:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted. Same as above.
aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled. Matters: Yes, for data protection and recovery. Should enable point_in_time_recovery.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK. Does not apply: design forbids KMS keys, default AWS encryption is fine.
aws_lambda_function.post_orders_lambda:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing. Does not apply: code-signing is optional and not required here.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ). Matters: Yes, this Lambda sends to SQS, but does not have DLQ configured. Recommend adding DLQ.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable. Does not apply: no sensitive env vars.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit. Does not apply: concurrency limit is optional.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC. Does not apply: design forbids VPC.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda. Does not apply: X-Ray is optional.
aws_lambda_function.consume_orders_lambda:
- CKV_AWS_272: code-signing validation. Does not apply.
- CKV_AWS_116: DLQ configured? No. Matters: Yes, this Lambda consumes from SQS and should have DLQ. But SQS event source mapping has maximum_retry_attempts=3 and the queue has DLQ, so this is handled at SQS level. DLQ on Lambda function is optional here.
- CKV_AWS_173: Env var encryption. Does not apply.
- CKV_AWS_115: Concurrency limit. Does not apply.
- CKV_AWS_117: VPC. Does not apply.
- CKV_AWS_50: X-Ray. Does not apply.
aws_lambda_function.get_orders_lambda:
- CKV_AWS_272: code-signing validation. Does not apply.
- CKV_AWS_116: DLQ configured? No. Matters: Yes, but this Lambda is invoked synchronously from API Gateway, so DLQ is less relevant. Optional.
- CKV_AWS_173: Env var encryption. Does not apply.
- CKV_AWS_115: Concurrency limit. Does not apply.
- CKV_AWS_117: VPC. Does not apply.
- CKV_AWS_50: X-Ray. Does not apply.
aws_cloudwatch_log_group.post_orders_lambda_log_group, consume_orders_lambda_log_group, get_orders_lambda_log_group:
- CKV_AWS_158: Ensure CloudWatch Log Group is encrypted by KMS. Does not apply: design forbids KMS keys.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year. Matters: Yes, logs retention is only 14 days but design requires 14 days, so no change.
aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway. Matters: Yes, but no explicit lifecycle create_before_destroy used. Optional improvement.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API. Matters: Yes, authorization is NONE on API methods, so open access. But design requires public REST API, so this is acceptable.
- CKV_AWS_217: Ensure Create before destroy for API deployments. Optional.
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled. Matters: Yes, no access logging configured.
- CKV_AWS_120: Ensure API Gateway caching is enabled. Does not apply: caching is optional.
- CKV_AWS_73: Ensure API Gateway has X-Ray Tracing enabled. Does not apply.
- CKV2_AWS_4: Ensure API Gateway stage have logging level defined as appropriate. Matters: Yes, no logging level set.
- CKV2_AWS_51: Ensure AWS API Gateway endpoints uses client certificate authentication. Does not apply: public API.
- CKV2_AWS_29: Ensure public API gateway are protected by WAF. Does not apply: no WAF required.
- CKV2_AWS_53: Ensure AWS API gateway request is validated. Matters: Yes, no request validation configured.
aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled. Does not apply: no event notifications required.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration. Does not apply: not required by design.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled. Does not apply: not required.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled. Does not apply: not required.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled. Does not apply.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default. Does not apply: design forbids KMS keys.

REVISE: aws_dynamodb_table.orders point_in_time_recovery = true