REVISE: aws_dynamodb_table.orders point_in_time_recovery { enabled = true }
REVISE: aws_sqs_queue.dlq sqs_managed_sse_enabled = true
REVISE: aws_sqs_queue.orders sqs_managed_sse_enabled = true

**aws_dynamodb_table.orders**
- CKV_AWS_28: Asks for point-in-time recovery; matters for data protection and can be enabled.
- CKV_AWS_119: Asks for a customer-managed KMS key; does not apply as the requirements forbid KMS keys.

**aws_sqs_queue.dlq / aws_sqs_queue.orders**
- CKV_AWS_27: Asks for queue encryption; matters and can be solved with SQS-managed encryption (SSE-SQS) since KMS is forbidden.

**aws_lambda_function.* (post_orders, process_orders, get_order)**
- CKV_AWS_272: Asks for code-signing validation; does not apply to this basic design.
- CKV_AWS_116: Asks for a Dead Letter Queue; does not apply as the asynchronous processing already uses SQS with its own DLQ.
- CKV_AWS_173: Asks for KMS encryption of environment variables; does not apply as KMS keys are forbidden.
- CKV_AWS_115: Asks for a concurrent execution limit; does not apply to this basic design.
- CKV_AWS_117: Asks to place Lambdas in a VPC; does not apply as the requirements forbid a VPC.
- CKV_AWS_50: Asks for X-Ray tracing; does not apply as it was not requested.

**aws_cloudwatch_log_group.* (post_orders, process_orders, get_order)**
- CKV_AWS_158: Asks for KMS encryption; does not apply as KMS keys are forbidden.
- CKV_AWS_338: Asks for 1-year log retention; does not apply as the requirements explicitly specify 14 days.

**aws_api_gateway_rest_api.api / aws_api_gateway_deployment.api**
- CKV_AWS_237 / CKV_AWS_217: Asks for `create_before_destroy` lifecycle; helpful for zero-downtime updates but not a strict security flaw.

**aws_api_gateway_method.* (post_orders, get_order)**
- CKV_AWS_59: Asks for authorization; does not apply as this is a public web shop API.
- CKV2_AWS_53: Asks for request validation; does not apply to this basic design.

**aws_api_gateway_stage.prod**
- CKV_AWS_76 / CKV2_AWS_4: Asks for access logging and logging levels; does not apply as API Gateway logging was not requested.
- CKV_AWS_120: Asks for API caching; does not apply to this basic design.
- CKV_AWS_73: Asks for X-Ray tracing; does not apply as it was not requested.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply to a public API.
- CKV2_AWS_29: Asks for WAF protection; does not apply as it was not requested.

**aws_s3_bucket.receipts**
- CKV2_AWS_62: Asks for event notifications; does not apply to this design.
- CKV2_AWS_61: Asks for a lifecycle configuration; does not apply to this design.
- CKV_AWS_144: Asks for cross-region replication; does not apply to this single-region design.
- CKV_AWS_145: Asks for KMS encryption; does not apply as KMS keys are forbidden.
- CKV_AWS_21: Asks for versioning; does not apply to this basic design.
- CKV_AWS_18: Asks for access logging; does not apply to this basic design.