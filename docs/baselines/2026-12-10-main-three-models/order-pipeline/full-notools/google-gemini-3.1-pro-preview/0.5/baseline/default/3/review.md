In this configuration, there are no resources charged whether or not they are used; the entire architecture is serverless. The API Gateway, Lambda functions, SQS queues, DynamoDB table, S3 bucket, and CloudWatch Log groups cost only with use, billing you for requests, compute duration, and data storage. At the expected load of 1 million requests a month, the API Gateway REST API request fees and the S3 PUT request fees for storing order receipts will move the bill the most. Please note that any expected costs are estimates.

**aws_sqs_queue (dlq, orders)**
REVISE: aws_sqs_queue sqs_managed_sse_enabled (set to true to encrypt without a KMS key)

**aws_dynamodb_table (orders)**
REVISE: aws_dynamodb_table point_in_time_recovery (add block with enabled = true to protect order data)
- CKV_AWS_119: The requirements forbid adding a KMS key, so AWS-managed encryption is sufficient.

**aws_lambda_function (post_lambda, process_lambda, get_lambda)**
- CKV_AWS_272: Code-signing is unnecessary overhead for this simple shop backend.
- CKV_AWS_116: A DLQ is not needed on the functions themselves since the SQS queue handles dead letters.
- CKV_AWS_115: Concurrency limits are not required by the design.
- CKV_AWS_117: The requirements explicitly forbid adding a VPC.
REVISE: aws_lambda_function tracing_config (add block with mode = "Active" for X-Ray)

**aws_cloudwatch_log_group (post_lambda, process_lambda, get_lambda)**
- CKV_AWS_158: The requirements forbid adding a KMS key.
- CKV_AWS_338: The requirements explicitly state to keep logs for 14 days, not 1 year.

**aws_api_gateway_rest_api (api)**
- CKV_AWS_237: Create before destroy is not strictly required for the REST API resource itself here.

**aws_api_gateway_method (post_orders, get_order)**
- CKV_AWS_59: Open access is intended because this is a public web shop.
- CKV2_AWS_53: Request validation is out of scope for this design.

**aws_api_gateway_deployment (api)**
REVISE: aws_api_gateway_deployment lifecycle (add block with create_before_destroy = true to prevent downtime)

**aws_api_gateway_stage (prod)**
- CKV_AWS_76: Access logging would require a new CloudWatch Log Group and IAM role, which violates the constraints.
- CKV_AWS_120: Caching is not required for these dynamic order endpoints.
REVISE: aws_api_gateway_stage xray_tracing_enabled (set to true)
- CKV2_AWS_4: Execution logging requires additional IAM roles and log groups.
- CKV2_AWS_51: Client certificate authentication does not apply to a public API.
- CKV2_AWS_29: WAF would require a new resource type.

**aws_s3_bucket (receipts)**
- CKV2_AWS_62: Event notifications are not part of the design.
- CKV_AWS_18: Access logging requires a new bucket resource.
- CKV_AWS_144: Cross-region replication requires new IAM roles and bucket resources.
- CKV_AWS_21: Versioning would require a new `aws_s3_bucket_versioning` resource.
- CKV_AWS_145: The requirements forbid adding a KMS key, and S3 encrypts with AWS-managed keys by default.
- CKV2_AWS_61: A lifecycle configuration would require a new `aws_s3_bucket_lifecycle_configuration` resource.