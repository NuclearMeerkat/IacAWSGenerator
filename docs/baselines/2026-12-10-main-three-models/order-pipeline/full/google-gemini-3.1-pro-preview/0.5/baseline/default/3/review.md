None of the resources in this configuration incur a standing charge whether or not they are used. API Gateway, Lambda, SQS, DynamoDB, S3, and CloudWatch Logs all cost only with use based on request volume, compute duration, and data storage. At the expected load of 1 million requests a month, the API Gateway REST API will move the bill the most; its per-request pricing is the highest component in this architecture, while the Lambda invocations, SQS messages, and DynamoDB on-demand requests will largely fall into or remain very close to the AWS free tier. All costs are estimates.

REVISE: aws_dynamodb_table point_in_time_recovery
REVISE: aws_sqs_queue sqs_managed_sse_enabled
REVISE: aws_api_gateway_rest_api lifecycle
REVISE: aws_api_gateway_deployment lifecycle
REVISE: aws_api_gateway_stage xray_tracing_enabled

**aws_dynamodb_table.orders**
- CKV_AWS_28: Asks for point-in-time recovery; matters to protect order data from accidental deletion.
- CKV_AWS_119: Asks for KMS CMK encryption; does not apply as the requirements forbid adding a KMS key.

**aws_sqs_queue.dlq / aws_sqs_queue.orders**
- CKV_AWS_27: Asks for queue encryption; matters and can be satisfied using SQS-managed encryption (SSE-SQS) without a KMS key.

**aws_lambda_function (all)**
- CKV_AWS_272: Asks for code-signing; does not apply for this small usage.
- CKV_AWS_116: Asks for a DLQ; does not apply as these are invoked synchronously or by SQS (which has its own DLQ).
- CKV_AWS_115: Asks for a concurrent execution limit; does not apply for this small usage.
- CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply as the requirements forbid adding a VPC.
- CKV_AWS_50: Asks for X-Ray tracing; matters for monitoring the distributed flow.

**aws_cloudwatch_log_group (all)**
- CKV_AWS_158: Asks for KMS encryption; does not apply as the requirements forbid adding a KMS key.
- CKV_AWS_338: Asks for 1-year log retention; does not apply as the requirements specify 14 days.

**aws_api_gateway_rest_api.api / aws_api_gateway_deployment.api**
- CKV_AWS_237 / CKV_AWS_217: Asks for `create_before_destroy`; matters to prevent downtime during updates.

**aws_api_gateway_method (all)**
- CKV_AWS_59: Asks to restrict open access; does not apply as this is a public web shop.
- CKV2_AWS_53: Asks for request validation; matters to reject bad payloads early.

**aws_api_gateway_stage.prod**
- CKV_AWS_76 / CKV2_AWS_4: Asks for access logging and log levels; matters for monitoring the public API.
- CKV_AWS_120: Asks for caching; does not apply as order data is dynamic.
- CKV_AWS_73: Asks for X-Ray tracing; matters for debugging.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply to a public web shop.
- CKV2_AWS_29: Asks for WAF protection; matters but requires new resources.

**aws_s3_bucket.receipts**
- CKV2_AWS_62: Asks for event notifications; does not apply as no events are needed.
- CKV_AWS_18: Asks for access logging; matters for auditing.
- CKV_AWS_144: Asks for cross-region replication; does not apply to this single-region design.
- CKV_AWS_21: Asks for versioning; matters to protect receipts, though it requires a new resource in modern Terraform.
- CKV_AWS_145: Asks for KMS encryption; does not apply as the requirements forbid adding a KMS key.
- CKV2_AWS_61: Asks for a lifecycle configuration; does not apply as no expiration is required.