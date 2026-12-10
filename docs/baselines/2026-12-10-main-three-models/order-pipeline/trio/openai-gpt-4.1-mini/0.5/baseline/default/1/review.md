aws_sqs_queue.orders_dlq:
- asks for data encryption on the SQS queue: matters, orders-dlq should be encrypted (default SSE-SQS)
aws_sqs_queue.orders:
- asks for data encryption on the SQS queue: matters, orders queue should be encrypted (default SSE-SQS)
aws_dynamodb_table.orders:
- asks for point in time recovery enabled: matters, add point_in_time_recovery { enabled = true }
- asks for encryption using KMS Customer Managed CMK: does not apply, design forbids KMS key; default AWS-managed encryption is acceptable
aws_lambda_function.post_orders:
- asks for code-signing validation: does not apply, not requested by design
- asks for dead letter queue configured: matters, add dead_letter_config with target_arn for failure handling
- asks for encryption of Lambda environment variables: matters, environment variables contain SQS queue URL; enable kms_key_arn with AWS managed key or leave unencrypted per design (no KMS key allowed)
- asks for function-level concurrency limit: does not matter, not specified in design
- asks for Lambda inside VPC: does not apply, design forbids VPC
- asks for X-Ray tracing enabled: does not matter, not specified
aws_lambda_function.consumer:
- same findings as post_orders Lambda, same applicability
aws_lambda_function.get_orders:
- same findings as post_orders Lambda, except environment variables do not contain sensitive data, so encryption less critical but still recommended if allowed
aws_api_gateway_rest_api.orders_api:
- asks for create before destroy lifecycle: does not matter for this design
- asks for no open access to backend resources: matters, authorization is NONE, consider adding authorization or resource policies, but design states REST API with no auth, so this is accepted
- asks for request validation enabled: matters, add request validator and method request models for POST and GET to validate input
aws_s3_bucket.order_receipts:
- asks for event notifications enabled: does not apply, no event notifications needed per design
- asks for public access block: satisfied, block_public_access configured
- asks for lifecycle configuration: does not apply, not required by design
- asks for access logging enabled: does not apply, not required by design
- asks for cross-region replication: does not apply, not required by design
- asks for versioning enabled: does not apply, not required by design
- asks for KMS encryption by default: does not apply, design forbids KMS key; default S3-managed encryption is acceptable
aws_cloudwatch_log_group.post_orders_logs, consumer_logs, get_orders_logs:
- asks for encryption by KMS: does not apply, design forbids KMS key
- asks for retention at least 1 year: does not apply, design requires 14 days retention only

Summary:  
- Encrypt SQS queues by enabling SSE (default is SSE-SQS, just add `kms_master_key_id = "alias/aws/sqs"` or omit since default).  
- Enable DynamoDB point in time recovery.  
- Add dead letter queue configuration to each Lambda function.  
- Add request validation on API Gateway methods.  

No KMS CMK or VPC or concurrency limits or code-signing or X-Ray tracing are required or allowed.  
CloudWatch logs retention is correctly set to 14 days per design.  
S3 bucket is private with public access block; no lifecycle or versioning required.  

No other attribute changes needed.