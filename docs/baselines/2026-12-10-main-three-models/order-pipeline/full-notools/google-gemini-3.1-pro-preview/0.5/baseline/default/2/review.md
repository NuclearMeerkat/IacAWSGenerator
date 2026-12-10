In this configuration, there are no resources that incur a standing charge whether or not they are used. All provisioned services—API Gateway, Lambda functions, SQS queues, DynamoDB (configured with on-demand billing), S3, and CloudWatch Logs—cost only with use. At your expected load of 1 million requests a month, the factors that would move the bill the most are the API Gateway REST API request fees and the S3 PUT operations for storing the JSON receipts. However, at this volume, the total estimated cost will be extremely low, as much of the usage will fall within or just slightly above the standard AWS Free Tier limits.

**aws_sqs_queue.orders_dlq / aws_sqs_queue.orders**
REVISE: aws_sqs_queue.orders_dlq: sqs_managed_sse_enabled = true
REVISE: aws_sqs_queue.orders: sqs_managed_sse_enabled = true
- CKV_AWS_27: Asks for queue encryption. Setting `sqs_managed_sse_enabled = true` encrypts the queue using AWS managed keys without requiring a customer-managed KMS key.

**aws_dynamodb_table.orders**
- CKV_AWS_28: Asks for point-in-time recovery. This matters for an orders table to prevent data loss; you can enable it with a `point_in_time_recovery` block.
- CKV_AWS_119: Asks for KMS CMK encryption. Does not apply as KMS keys are excluded by the requirements.

**aws_cloudwatch_log_group.producer_logs / consumer_logs / reader_logs**
- CKV_AWS_158: Asks for KMS encryption. Does not apply due to the no-KMS requirement.
- CKV_AWS_338: Asks for 1-year log retention. Does not apply as the requirements explicitly specify 14 days.

**aws_lambda_function.producer / consumer / reader**
- CKV_AWS_272: Asks for code-signing validation. Does not apply to this basic architecture.
- CKV_AWS_116: Asks for a Dead Letter Queue. Does not apply; the consumer reads from SQS (which has its own DLQ), and the others are synchronous API handlers.
- CKV_AWS_115: Asks for a concurrent execution limit. Does not apply as no specific limits were requested.
- CKV_AWS_117: Asks to deploy inside a VPC. Does not apply as VPCs are explicitly excluded by the requirements.
- CKV_AWS_50: Asks for X-Ray tracing. Does not apply as it was not requested.

**aws_api_gateway_rest_api.api**
- CKV_AWS_237: Asks for `create_before_destroy`. This is a good practice for API Gateway to avoid downtime during updates.

**aws_api_gateway_method.post_orders / get_order**
- CKV_AWS_59: Asks to restrict open access. Does not apply as this is a public web shop API.
- CKV2_AWS_53: Asks for request validation. A good practice, but requires additional resources (models/validators) beyond a simple attribute change.

**aws_api_gateway_deployment.api_deployment**
- CKV_AWS_217: Asks for `create_before_destroy` on deployments. This matters to ensure zero-downtime deployments.

**aws_api_gateway_stage.api_stage**
- CKV_AWS_76 / CKV2_AWS_4: Asks for access logging. This matters for production APIs, but requires additional IAM roles and log group resources.
- CKV_AWS_120: Asks for caching. Does not apply as it was not requested.
- CKV_AWS_73: Asks for X-Ray tracing. Does not apply as it was not requested.
- CKV2_AWS_51: Asks for client certificate authentication. Does not apply to a public web shop.
- CKV2_AWS_29: Asks for WAF protection. Does not apply as it was not requested.

**aws_s3_bucket.order_receipts**
- CKV2_AWS_62: Asks for event notifications. Does not apply as no downstream processing is required.
- CKV_AWS_145: Asks for KMS encryption. Does not apply due to the no-KMS requirement.
- CKV2_AWS_61: Asks for a lifecycle configuration. Does not apply as no archival rules were requested.
- CKV_AWS_18: Asks for access logging. Does not apply as it was not requested.
- CKV_AWS_144: Asks for cross-region replication. Does not apply to this single-region setup.
- CKV_AWS_21: Asks for versioning. This matters for order receipts to prevent accidental overwrites, but requires a separate `aws_s3_bucket_versioning` resource in AWS provider 5.x.