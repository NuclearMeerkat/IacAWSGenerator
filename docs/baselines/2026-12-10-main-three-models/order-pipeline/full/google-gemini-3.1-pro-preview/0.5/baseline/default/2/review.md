In this configuration, there are no resources that incur a standing charge; everything is billed entirely based on usage. The API Gateway REST API, Lambda functions, SQS queues, DynamoDB table (configured with on-demand billing), S3 bucket, and CloudWatch Logs all cost only when actively processing requests or storing data, while the IAM roles are completely free. At a load of 1 million requests per month, the API Gateway REST API will move the bill the most, with an estimated cost of around $3.50 to $4.00 for the requests alone, followed by the DynamoDB write requests and Lambda compute durations.

**aws_dynamodb_table.orders**
- CKV_AWS_28: Asks for point-in-time recovery. This matters for a production orders table to prevent accidental data loss.
REVISE: aws_dynamodb_table.orders point_in_time_recovery
- CKV_AWS_119: Asks for a customer-managed KMS key. Does not apply because the constraints forbid adding a KMS key.

**aws_sqs_queue.orders_dlq**
- CKV_AWS_27: Asks for queue encryption. This matters to protect message data at rest, which can be done with SQS-managed keys.
REVISE: aws_sqs_queue.orders_dlq sqs_managed_sse_enabled

**aws_sqs_queue.orders**
- CKV_AWS_27: Asks for queue encryption. This matters to protect message data at rest.
REVISE: aws_sqs_queue.orders sqs_managed_sse_enabled

**aws_api_gateway_rest_api.api**
- CKV_AWS_237: Asks for create_before_destroy lifecycle. This matters to avoid downtime during API updates.

**aws_api_gateway_method.post_orders**
- CKV_AWS_59: Asks for authorization. Does not apply because this is a public web shop API.
- CKV2_AWS_53: Asks for request validation. This matters to prevent malformed requests from reaching the backend, though it requires defining models.

**aws_api_gateway_method.get_order**
- CKV_AWS_59: Asks for authorization. Does not apply because this is a public web shop API.
- CKV2_AWS_53: Asks for request validation. This matters to ensure the ID parameter is provided.

**aws_api_gateway_deployment.api**
- CKV_AWS_217: Asks for create_before_destroy lifecycle. This matters to avoid downtime during deployments.

**aws_api_gateway_stage.prod**
- CKV_AWS_76: Asks for access logging. This matters for monitoring and debugging API traffic.
- CKV_AWS_120: Asks for API caching. Does not apply as caching is not required for this design.
- CKV_AWS_73: Asks for X-Ray tracing. Does not apply as tracing was not requested.
- CKV2_AWS_4: Asks for logging level configuration. This matters for operational visibility.
- CKV2_AWS_51: Asks for client certificate authentication. Does not apply to a public web shop.
- CKV2_AWS_29: Asks for WAF protection. Does not apply as WAF was not requested.

**aws_cloudwatch_log_group.post_orders**
- CKV_AWS_158: Asks for KMS encryption. Does not apply because the constraints forbid adding a KMS key.
- CKV_AWS_338: Asks for 1-year log retention. Does not apply because the constraints explicitly require 14 days.

**aws_cloudwatch_log_group.process_orders**
- CKV_AWS_158: Asks for KMS encryption. Does not apply because the constraints forbid adding a KMS key.
- CKV_AWS_338: Asks for 1-year log retention. Does not apply because the constraints explicitly require 14 days.

**aws_cloudwatch_log_group.get_order**
- CKV_AWS_158: Asks for KMS encryption. Does not apply because the constraints forbid adding a KMS key.
- CKV_AWS_338: Asks for 1-year log retention. Does not apply because the constraints explicitly require 14 days.

**aws_lambda_function.post_orders**
- CKV_AWS_272: Asks for code-signing. Does not apply as it is overkill for this simple architecture.
- CKV_AWS_116: Asks for a DLQ. Does not apply as this is a synchronous API Gateway integration.
- CKV_AWS_115: Asks for a concurrent execution limit. Does not apply as default concurrency is acceptable here.
- CKV_AWS_117: Asks to place the Lambda in a VPC. Does not apply because the constraints forbid adding a VPC.
- CKV_AWS_50: Asks for X-Ray tracing. Does not apply as tracing was not requested.

**aws_lambda_function.process_orders**
- CKV_AWS_272: Asks for code-signing. Does not apply.
- CKV_AWS_116: Asks for a DLQ. Does not apply because the DLQ is already configured on the SQS event source.
- CKV_AWS_115: Asks for a concurrent execution limit. Does not apply.
- CKV_AWS_117: Asks to place the Lambda in a VPC. Does not apply because the constraints forbid adding a VPC.
- CKV_AWS_50: Asks for X-Ray tracing. Does not apply.

**aws_lambda_function.get_order**
- CKV_AWS_272: Asks for code-signing. Does not apply.
- CKV_AWS_116: Asks for a DLQ. Does not apply as this is a synchronous API Gateway integration.
- CKV_AWS_115: Asks for a concurrent execution limit. Does not apply.
- CKV_AWS_117: Asks to place the Lambda in a VPC. Does not apply because the constraints forbid adding a VPC.
- CKV_AWS_50: Asks for X-Ray tracing. Does not apply.

**aws_s3_bucket.order_receipts**
- CKV2_AWS_62: Asks for event notifications. Does not apply as no downstream processing of receipts is required.
- CKV_AWS_18: Asks for access logging. Does not apply as this is an internal bucket for receipts.
- CKV_AWS_144: Asks for cross-region replication. Does not apply as this is a single-region deployment.
- CKV_AWS_21: Asks for versioning. Does not apply as receipt overwrites are not expected.
- CKV_AWS_145: Asks for KMS encryption. Does not apply because the constraints forbid adding a KMS key.
- CKV2_AWS_61: Asks for a lifecycle configuration. Does not apply as no retention policy was specified for receipts.