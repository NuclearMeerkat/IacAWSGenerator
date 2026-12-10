This configuration incurs zero standing charges; every resource costs only when used. The API Gateway HTTP API, Lambda function, DynamoDB table (configured for on-demand pay-per-request), and CloudWatch Logs are all billed strictly based on active usage such as the number of requests, compute duration, database read/write operations, and log data ingested. Because this is an internal tool, your monthly bill will likely be completely covered by the AWS Free Tier or amount to a very small estimated cost. If usage were to scale significantly, the Lambda function's execution duration and DynamoDB write requests would move the bill the most.

**aws_dynamodb_table.notes**
- CKV_AWS_28 (Point in time recovery): Optional. While helpful for backups, it is not strictly required for a basic internal notes table.
- CKV_AWS_119 (KMS CMK encryption): Does not apply. AWS-managed encryption is sufficient for internal notes; a customer-managed key is unnecessary overhead here.

**aws_cloudwatch_log_group.lambda_logs**
- CKV_AWS_158 (KMS encryption): Does not apply. AWS-managed encryption is fine for standard Lambda execution logs.
- CKV_AWS_338 (1-year retention): Does not apply. The requirements explicitly specify a 7-day retention period.

**aws_lambda_function.notes_handler**
- CKV_AWS_272 (Code-signing): Does not apply. Overkill for a simple internal tool.
- CKV_AWS_116 (DLQ): Does not apply. The Lambda is invoked synchronously by API Gateway, so a Dead Letter Queue for asynchronous invocations is not applicable.
- CKV_AWS_173 (Env var encryption): Does not apply. The only environment variable is the table name, which is not a secret.
- CKV_AWS_115 (Concurrency limit): Optional. Not required unless you need to strictly cap costs or downstream throughput.
- CKV_AWS_117 (VPC): Does not apply. The function only needs to reach DynamoDB, which is accessible via AWS APIs without a VPC.
- CKV_AWS_50 (X-Ray tracing): Optional. Good for observability but not requested.

**aws_apigatewayv2_route.get_health** and **aws_apigatewayv2_route.post_notes**
- CKV_AWS_309 (Authorization type): Does not apply. While this is an internal tool, the design does not specify an authorizer (like JWT or IAM). Implementing one would require additional resources beyond a simple attribute change.