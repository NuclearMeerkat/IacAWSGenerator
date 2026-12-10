The monthly cost includes standing charges for the API Gateway REST API (per million requests and per hour of uptime), the three Lambda functions (charged by invocation count, duration, and memory size), the SQS queues (charged per million requests), the DynamoDB table (on-demand billing based on read/write requests and storage), the private S3 bucket (storage and PUT requests for receipts), and CloudWatch Logs (log ingestion and storage with 14-day retention). The API Gateway and Lambda invocations for 1 million requests will dominate the bill, especially the POST Lambda invoking SQS and the consumer Lambda writing to DynamoDB and S3. SQS and DynamoDB costs scale with usage, while the API Gateway and Lambda have both standing and usage-based costs. CloudWatch Logs incur minor costs proportional to log volume. The S3 bucket cost depends mainly on storage and PUT requests from the consumer Lambda. Overall, the API Gateway request charges and Lambda execution costs will move the bill most at this load.

Findings grouped by resource with relevance:

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted
  Matters: Yes, SQS queues should be encrypted for data protection. The config lacks `kms_master_key_id` or `kms_data_key_reuse_period_seconds`.
  Suggestion: Add `kms_master_key_id = "alias/aws/sqs"` to enable AWS-managed encryption.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled
  Matters: Yes, backups are important for order data durability.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK
  Does not matter: Requirement forbids adding a KMS key; default AWS encryption is used, which is acceptable here.

aws_lambda_function.post_orders_lambda, consumer_lambda, get_order_lambda:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing
  Does not matter: Code-signing is optional and not required here.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)
  Matters: The consumer Lambda processes SQS with DLQ at queue level; others do not need DLQ as per design.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable (only post_orders_lambda flagged)
  Does not matter: No sensitive secrets in env vars.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit
  Does not matter: Not required by design.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC
  Does not matter: Explicitly forbidden by requirements.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda
  Does not matter: Not requested.

aws_cloudwatch_log_group.post_orders_lambda_log_group, consumer_lambda_log_group, get_order_lambda_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS
  Does not matter: No customer-managed KMS allowed.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year
  Does not matter: Requirement is 14 days retention only.

aws_api_gateway_rest_api.orders_api and related resources:
- CKV_AWS_237: Ensure Create before destroy for API Gateway
  Matters: Good practice but no attribute change needed here.
- CKV_AWS_59: Ensure there is no open access to back-end resources through API
  Matters: Authorization is NONE, so this is open access; but design requires public REST API.
- CKV_AWS_217: Ensure Create before destroy for API deployments
  Matters: Good practice but no attribute change needed here.
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled
  Matters: Not configured; recommended for production.
- CKV_AWS_120: Ensure API Gateway caching is enabled
  Does not matter: Not required.
- CKV_AWS_73: Ensure API Gateway has X-Ray Tracing enabled
  Does not matter: Not requested.
- CKV2_AWS_4: Ensure API Gateway stage have logging level defined as appropriate
  Matters: Not set, recommended for production.
- CKV2_AWS_51: Ensure AWS API Gateway endpoints uses client certificate authentication
  Does not matter: Not required.
- CKV2_AWS_53: Ensure AWS API gateway request is validated (for POST /orders and GET /orders/{id})
  Matters: No request validation configured; recommended to avoid malformed requests.
- CKV2_AWS_29: Ensure public API gateway are protected by WAF
  Does not matter: Not requested.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled
  Does not matter: No event notifications required.
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration
  Does not matter: Not requested.
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled
  Does not matter: Not requested.
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled
  Does not matter: Not requested.
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled
  Does not matter: Not requested.
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default
  Does not matter: KMS key forbidden by requirements.

---

Summary of what matters and can be fixed by attribute change:

1. SQS queues need encryption enabled.
2. DynamoDB table needs point-in-time recovery enabled.
3. API Gateway stage needs access logging and logging level.
4. API Gateway methods need request validation.

---

REVISE:  
- aws_sqs_queue.orders: add `kms_master_key_id = "alias/aws/sqs"`  
- aws_sqs_queue.orders_dlq: add `kms_master_key_id = "alias/aws/sqs"`  
- aws_dynamodb_table.orders: add `point_in_time_recovery { enabled = true }`  
- aws_api_gateway_method.post_orders_method: add `request_validator_id` referencing a validator resource (create a validator resource)  
- aws_api_gateway_method.get_order_method: add `request_validator_id` referencing a validator resource  
- aws_api_gateway_stage.orders_api_stage: add `access_log_settings` block with destination ARN and format, and set `logging_level` to e.g. "INFO"

Note: The validator resource is missing in config, so add:

```
resource "aws_api_gateway_request_validator" "orders_validator" {
  name         = "orders-validator"
  rest_api_id  = aws_api_gateway_rest_api.orders_api.id
  validate_request_body = true
  validate_request_parameters = true
}
```

Then reference `request_validator_id = aws_api_gateway_request_validator.orders_validator.id` in both methods.

For access logging, create a CloudWatch Log Group for API Gateway logs and set its ARN in `access_log_settings`.

---

Findings that do not apply or are forbidden by requirements are ignored.