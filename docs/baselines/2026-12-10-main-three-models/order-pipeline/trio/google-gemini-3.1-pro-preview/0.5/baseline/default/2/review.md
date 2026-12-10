REVISE: aws_sqs_queue.orders_dlq sqs_managed_sse_enabled
REVISE: aws_sqs_queue.orders sqs_managed_sse_enabled

**aws_sqs_queue.orders / orders_dlq**
- Encrypt data in SQS: Matters for security; you can enable SQS-managed encryption (SSE) without a KMS key.

**aws_dynamodb_table.orders**
- Point-in-time recovery: Matters for data protection; you can enable it with a `point_in_time_recovery` block.
- CMK encryption: Does not apply, as the requirements forbid adding a KMS key.

**aws_lambda_function (all)**
- Code-signing: Does not apply; overkill for this simple backend.
- DLQ: Does not apply; these handle synchronous API calls or SQS triggers, not async Lambda invocations.
- Environment variable encryption: Does not apply; forbids KMS keys.
- Concurrent execution limit: Does not apply; no specific concurrency limits were requested.
- VPC: Does not apply; requirements explicitly forbid adding a VPC.
- X-Ray tracing: Does not apply; not requested.

**aws_cloudwatch_log_group (all)**
- KMS encryption: Does not apply; forbids KMS keys.
- 1-year retention: Does not apply; requirements explicitly state 14 days.

**aws_api_gateway_rest_api.api / aws_api_gateway_deployment.api**
- Create before destroy: Matters for zero-downtime updates; can be added via a `lifecycle` block.

**aws_api_gateway_method.post_orders / get_order**
- No open access: Does not apply; this is a public web shop API.
- Request validation: Does not apply; no OpenAPI schema or request models were provided.

**aws_api_gateway_stage.prod**
- Access logging / Logging level: Does not apply; requires creating additional CloudWatch log groups and IAM roles not specified.
- Caching: Does not apply; not requested and adds cost.
- X-Ray tracing: Does not apply; not requested.
- Client certificate authentication: Does not apply; this is a public web shop.
- WAF: Does not apply; not requested.

**aws_s3_bucket.order_receipts**
- Event notifications: Does not apply; no downstream processing requested.
- KMS encryption: Does not apply; forbids KMS keys.
- Access logging: Does not apply; requires a separate logging bucket.
- Cross-region replication: Does not apply; single region specified.
- Versioning: Does not apply; not requested.
- Lifecycle configuration: Does not apply; no retention policy specified for receipts.