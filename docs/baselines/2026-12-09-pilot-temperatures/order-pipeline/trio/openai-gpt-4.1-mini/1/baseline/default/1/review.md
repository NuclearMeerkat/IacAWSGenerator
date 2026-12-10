Findings grouped by resource:

aws_sqs_queue.orders and aws_sqs_queue.orders_dlq:
- CKV_AWS_27: Ensure all data stored in the SQS queue is encrypted  
  This matters for data security but the design forbids adding a KMS key and the queues hold order messages, which may be sensitive. The default SQS server-side encryption (SSE) with AWS managed keys can be enabled by setting `kms_master_key_id = "alias/aws/sqs"` on both queues.  
- No alternative attribute change suggested to disable encryption checks except enabling SSE with the default AWS managed key.

aws_dynamodb_table.orders:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled  
  Point in time recovery is good for data safety, plausible for orders data. Add `point_in_time_recovery { enabled = true }`.  
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK  
  This rules out using the default AWS managed key; design forbids adding a KMS key, so this finding does not apply as per design constraints.

aws_lambda_function.post_orders_lambda, aws_lambda_function.process_orders_lambda, aws_lambda_function.get_orders_lambda:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing  
  Optional security feature, not mandatory here, no code signing configured or requested.  
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ)  
  A DLQ is advisable but not mandatory; design enforces SQS DLQ only for the processing lambda queue; the other Lambdas don't produce asynchronous events that would need a Lambda DLQ.  
- CKV_AWS_173: Check encryption settings for Lambda environmental variable  
  The environment variables contain names and URLs, not secrets; no KMS usage as per design, so this finding does not apply.  
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit  
  This is optional throttling; not required here.  
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC  
  Design explicitly forbids Lambda inside a VPC, so this finding does not apply.  
- CKV_AWS_50: X-Ray tracing is enabled for Lambda  
  Tracing is optional, not requested, so this does not apply.

aws_cloudwatch_log_group.post_orders_lambda_log_group, aws_cloudwatch_log_group.process_orders_lambda_log_group, aws_cloudwatch_log_group.get_orders_lambda_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS  
  KMS usage is forbidden, so this finding does not apply.  
- CKV_AWS_338: Ensure CloudWatch log groups retain logs for at least 1 year  
  The design states 14 days, so this is explicitly shorter. This finding advises longer retention than requested; no change needed as it conflicts with design.

aws_api_gateway_rest_api.orders_api and related API Gateway resources/methods:
- CKV_AWS_237: Ensure Create before destroy for API Gateway  
  Probably relates to lifecycle meta, not visible in config. No direct change without breaking intention.  
- CKV_AWS_59: Ensure there is no open access to back-end resources through API  
  The API methods use authorization = "NONE" as required; securing with auth is not requested. Could be a risk but design insists on public.  
- CKV_AWS_217: Ensure Create before destroy for API deployments  
  Similar to above, no config to fix here.  
- CKV2_AWS_53: Ensure AWS API Gateway request is validated  
  No request validation resource defined; adding one is optional but advisable to harden the API.  
  This could be addressed by defining request models and validation on methods.

aws_s3_bucket.order_receipts:
- CKV2_AWS_62: Ensure S3 buckets should have event notifications enabled  
  Not required in design; no events needed.  
- CKV2_AWS_6: Ensure that S3 bucket has a Public Access block  
  Public access block is enabled as required.  
- CKV2_AWS_61: Ensure that an S3 bucket has a lifecycle configuration  
  Not requested; bucket holds receipts perhaps only needed per design timeframe.  
- CKV_AWS_18: Ensure the S3 bucket has access logging enabled  
  Not requested; would add cost and complexity.  
- CKV_AWS_144: Ensure that S3 bucket has cross-region replication enabled  
  Not requested; no replication needed.  
- CKV_AWS_21: Ensure all data stored in the S3 bucket have versioning enabled  
  Versioning disabled explicitly by design.  
- CKV_AWS_145: Ensure that S3 buckets are encrypted with KMS by default  
  KMS forbidden; default bucket encryption not set (e.g. AES256). Enabling default encryption with AES256 (not KMS) is a good practice and possible.

Summary:

- SQS queues: Enable SSE with AWS managed key (kms_master_key_id = "alias/aws/sqs") to fix encryption finding.
- DynamoDB: Enable point-in-time recovery (point_in_time_recovery { enabled = true }) to fix backup finding.
- S3 bucket: Add default encryption with AES256 (server_side_encryption_configuration with AES256) to improve security and partly satisfy encryption finding without KMS.
- API Gateway: Add request validation to satisfy validation findings, but design allows skipping.
- Lambda and Logging KMS encryption, VPC, DLQ, concurrency limit, signing findings do not apply or are out of scope due to design constraints or are optional.

No findings require changes to resource types or adding new secrets.

REVISE: aws_dynamodb_table.orders point_in_time_recovery.enabled  
REVISE: aws_sqs_queue.orders kms_master_key_id  
REVISE: aws_sqs_queue.orders_dlq kms_master_key_id  
REVISE: aws_s3_bucket.order_receipts server_side_encryption_configuration.rule.apply_server_side_encryption_by_default.sse_algorithm