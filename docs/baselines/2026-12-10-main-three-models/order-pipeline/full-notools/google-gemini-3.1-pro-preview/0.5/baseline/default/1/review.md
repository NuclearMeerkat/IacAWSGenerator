This configuration has no resources that incur a standing charge; you pay nothing if the system is idle. All provisioned resources—API Gateway, Lambda functions, SQS queues, DynamoDB (configured as on-demand), S3, and CloudWatch Logs—are charged only with use based on request volume, compute duration, and data storage. At the expected load of 1 million requests a month, the factors that will move your bill the most are the S3 PUT requests and the API Gateway REST API. In eu-central-1, 1 million S3 PUT requests cost an estimated $5.40, and 1 million REST API calls cost an estimated $3.50, making them the largest components of a monthly bill that will likely total around $10 to $15 before any free tier discounts.

REVISE: aws_sqs_queue.dlq (add sqs_managed_sse_enabled = true)
REVISE: aws_sqs_queue.orders (add sqs_managed_sse_enabled = true)
REVISE: aws_dynamodb_table.orders (add point_in_time_recovery block with enabled = true)
REVISE: aws_api_gateway_rest_api.api (add lifecycle block with create_before_destroy = true)
REVISE: aws_api_gateway_deployment.api_deployment (add lifecycle block with create_before_destroy = true)

**SQS Queues (dlq, orders)**
- CKV_AWS_27: Asks for queue encryption; matters, enable SQS-managed SSE since KMS keys are forbidden.

**DynamoDB Table (orders)**
- CKV_AWS_28: Asks for point-in-time recovery; matters for production order data.
- CKV_AWS_119: Asks for KMS encryption; does not apply as KMS keys are forbidden.

**Lambda Functions (post, worker, get)**
- CKV_AWS_272: Asks for code-signing validation; does not apply to this simple setup.
- CKV_AWS_116: Asks for a Lambda DLQ; does not apply as the worker uses SQS redrive and the APIs are synchronous.
- CKV_AWS_115: Asks for a concurrent execution limit; does not apply as no limit was requested.
- CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply as VPCs are forbidden.
- CKV_AWS_50: Asks for X-Ray tracing; does not apply as tracing was not requested.

**CloudWatch Log Groups (post_log, worker_log, get_log)**
- CKV_AWS_158: Asks for KMS encryption; does not apply as KMS keys are forbidden.
- CKV_AWS_338: Asks for 1-year retention; does not apply as the requirements specify 14 days.

**API Gateway REST API & Deployment (api, api_deployment)**
- CKV_AWS_237, CKV_AWS_217: Asks for create_before_destroy lifecycle hooks; matters to prevent downtime during updates.

**API Gateway Methods (post_orders, get_order)**
- CKV_AWS_59: Asks to restrict open access; does not apply as this is a public web shop.
- CKV2_AWS_53: Asks for request validation; does not apply as it requires adding a new request validator resource.

**API Gateway Stage (prod)**
- CKV_AWS_76, CKV2_AWS_4: Asks for access logging and logging levels; does not apply as it requires new IAM roles and method setting resources.
- CKV_AWS_120: Asks for caching; does not apply as it was not requested.
- CKV_AWS_73: Asks for X-Ray tracing; does not apply as tracing was not requested.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply to a public web shop.
- CKV2_AWS_29: Asks for WAF protection; does not apply as it requires adding a new WAF resource.

**S3 Bucket (receipts)**
- CKV2_AWS_62: Asks for event notifications; does not apply as no events are needed.
- CKV2_AWS_61: Asks for a lifecycle configuration; does not apply as it was not requested.
- CKV_AWS_18: Asks for access logging; does not apply as it was not requested.
- CKV_AWS_144: Asks for cross-region replication; does not apply as it was not requested.
- CKV_AWS_21: Asks for versioning; does not apply as it requires a new versioning resource.
- CKV_AWS_145: Asks for KMS encryption; does not apply as KMS keys are forbidden.