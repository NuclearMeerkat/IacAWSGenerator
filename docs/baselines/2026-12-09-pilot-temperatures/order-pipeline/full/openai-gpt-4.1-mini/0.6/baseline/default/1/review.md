The main standing charges come from the REST API Gateway REST API, the SQS queues (orders and orders-dlq), the DynamoDB table with on-demand billing, and the S3 bucket (order-receipts). The Lambdas incur charges only when invoked; with about 1 million requests per month, Lambda invocation and execution time costs will be noticeable but moderate. The DynamoDB costs depend on read/write units used; writing each order and reading on GET will contribute significantly. S3 costs scale with the amount of stored receipt data and requests but are generally low for typical JSON receipts. CloudWatch Logs incur minor charges based on log volume and retention (14 days). API Gateway charges include a per-million-requests fee and data transfer costs. The dead-letter queue and IAM roles carry negligible cost. The biggest cost driver at this load is expected to be the Lambda executions and DynamoDB on-demand usage.

Findings by resource with plain relevance and fix suggestions:

aws_sqs_queue.orders, aws_sqs_queue.orders_dlq:
- Asks for encryption of data stored in SQS queues.
- Matters: Yes, no SSE configured.
- Fix: Add server_side_encryption block to both queues.

aws_dynamodb_table.orders:
- Asks for point-in-time recovery enabled.
- Matters: Yes, not configured.
- Fix: Add point_in_time_recovery { enabled = true } block.
- Asks for KMS customer managed key encryption.
- Matters: No, design forbids KMS key. Default AWS encryption is active.

aws_lambda_function.post_orders, process_orders, get_orders:
- Asks for code-signing validation.
- Matters: No, optional.
- Asks for DLQ configured.
- Matters: Yes, none configured.
- Fix: Add dead_letter_config block referencing a DLQ.
- Asks for concurrency limit.
- Matters: No, not requested.
- Asks for VPC config.
- Matters: No, forbidden.
- Asks for X-Ray tracing.
- Matters: No, not requested.

aws_cloudwatch_log_group.post_orders, process_orders, get_orders:
- Asks for KMS encryption.
- Matters: No, forbidden.
- Asks for 1 year retention.
- Matters: No, 14 days requested.

aws_api_gateway_method.post_orders, get_orders:
- Asks for no open backend access (authorization).
- Matters: Yes, authorization = NONE means open access.
- Design does not require auth, so no fix.
- Asks for request validation enabled.
- Matters: Yes, no request_validator_id set.
- Fix: Add request_validator_id attribute to methods.

aws_s3_bucket.order_receipts:
- Asks for public access block.
- Matters: Yes, none configured.
- Fix: Add aws_s3_bucket_public_access_block resource or block_public_acls and block_public_policy attributes if available.

Other S3 bucket findings (versioning, lifecycle, encryption, logging, replication, event notification):
- Do not matter per design.

REVISE:  
- aws_sqs_queue.orders: add server_side_encryption block  
- aws_sqs_queue.orders_dlq: add server_side_encryption block  
- aws_dynamodb_table.orders: add point_in_time_recovery { enabled = true }  
- aws_lambda_function.post_orders: add dead_letter_config block  
- aws_lambda_function.process_orders: add dead_letter_config block  
- aws_lambda_function.get_orders: add dead_letter_config block  
- aws_api_gateway_method.post_orders: add request_validator_id attribute  
- aws_api_gateway_method.get_orders: add request_validator_id attribute  
- aws_s3_bucket.order_receipts: add public access block configuration  

These attribute changes align with design and fix important findings.