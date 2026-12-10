REVISE: aws_sqs_queue.orders_dlq (sqs_managed_sse_enabled)
REVISE: aws_sqs_queue.orders (sqs_managed_sse_enabled)
REVISE: aws_dynamodb_table.orders (point_in_time_recovery)

**SQS Queues (`aws_sqs_queue.orders_dlq`, `aws_sqs_queue.orders`)**
- CKV_AWS_27: Asks to encrypt the queue; matters, and can be fixed by enabling SQS-managed SSE without adding a KMS key.

**DynamoDB Table (`aws_dynamodb_table.orders`)**
- CKV_AWS_28: Asks for point-in-time recovery; matters for an orders table to prevent accidental data loss.
- CKV_AWS_119: Asks for a customer-managed KMS key; does not apply because the requirements forbid adding a KMS key.

**CloudWatch Log Groups**
- CKV_AWS_158: Asks for KMS encryption; does not apply because no KMS keys are allowed.
- CKV_AWS_338: Asks for 1-year retention; does not apply because the requirements explicitly specify 14 days.

**Lambda Functions**
- CKV_AWS_117: Asks to run inside a VPC; does not apply because the requirements forbid adding a VPC.
- CKV_AWS_173: Asks for KMS encryption of environment variables; does not apply because no KMS keys are allowed.
- CKV_AWS_116: Asks for a DLQ; does not apply because the SQS consumer relies on the queue's DLQ, and the API functions are synchronous.
- CKV_AWS_272: Asks for code-signing; does not apply as it is unnecessary overhead for this design.
- CKV_AWS_115: Asks for a concurrency limit; does not apply for a small-usage public shop.
- CKV_AWS_50: Asks for X-Ray tracing; does not apply as tracing was not requested.

**API Gateway**
- CKV_AWS_59: Asks to restrict access; does not apply because this is a public web shop.
- CKV_AWS_237, CKV_AWS_217: Asks for `create_before_destroy` lifecycle rules; good practice for zero-downtime deployments but requires a lifecycle block rather than a simple attribute change.
- CKV_AWS_76, CKV2_AWS_4: Asks for access logging and logging levels; does not apply as it requires new IAM roles and log groups not in the requirements.
- CKV_AWS_120: Asks for caching; does not apply for a small-usage REST API.
- CKV_AWS_73: Asks for X-Ray tracing; does not apply as tracing was not requested.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply to a public web shop.
- CKV2_AWS_53: Asks for request validation; does not apply as no OpenAPI schema or models were provided.
- CKV2_AWS_29: Asks for WAF; does not apply as WAF was not requested.

**S3 Bucket (`aws_s3_bucket.order_receipts`)**
- CKV_AWS_145: Asks for KMS encryption; does not apply because no KMS keys are allowed.
- CKV_AWS_18: Asks for access logging; does not apply as it requires a separate logging bucket.
- CKV_AWS_144: Asks for cross-region replication; does not apply to a single-region design.
- CKV_AWS_21: Asks for versioning; does not apply as receipts are written once per order and not updated.
- CKV2_AWS_61: Asks for a lifecycle configuration; does not apply as no retention policy was specified for receipts.
- CKV2_AWS_62: Asks for event notifications; does not apply as no downstream processing is required.