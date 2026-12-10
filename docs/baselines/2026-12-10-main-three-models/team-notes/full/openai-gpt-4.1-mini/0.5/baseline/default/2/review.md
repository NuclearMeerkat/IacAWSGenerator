The monthly cost will include the HTTP API Gateway, which charges per million requests and data transfer—billed only when the API is used. The Lambda function incurs cost by number of invocations, duration, and allocated memory, so it costs only with use. The DynamoDB table with on-demand billing charges per read/write request units used, so costs scale with usage. The IAM roles and policies are free. CloudWatch Logs for Lambda incur cost based on data ingestion and storage, with 7-day retention limiting storage cost. At small usage, the biggest cost driver is likely the Lambda invocations and DynamoDB on-demand requests, with API Gateway charges usually smaller unless traffic is very high. The figures are estimates without exact usage numbers.

Findings grouped by resource:

aws_dynamodb_table.notes:
- CKV_AWS_28: Enable point in time recovery (backup). Matters for data durability, recommended to enable.
- CKV_AWS_119: Use customer-managed KMS key for encryption. Matters if data sensitivity requires CMK; otherwise AWS-managed encryption is default and may suffice.

aws_lambda_function.internal_notes_lambda:
- CKV_AWS_272: Configure Lambda code signing validation. Optional security enhancement, not strictly required.
- CKV_AWS_116: Configure Dead Letter Queue (DLQ). Useful for error handling but not strictly required.
- CKV_AWS_173: Encrypt Lambda environment variables. Environment variables hold table name only, low sensitivity, so encryption less critical here.
- CKV_AWS_115: Set function-level concurrency limit. Optional for controlling costs and throttling.
- CKV_AWS_117: Place Lambda inside a VPC. Not required here as Lambda accesses DynamoDB and API Gateway only.
- CKV_AWS_50: Enable X-Ray tracing for Lambda. Optional for observability.

aws_cloudwatch_log_group.lambda_log_group:
- CKV_AWS_158: Encrypt log group with KMS. Recommended for sensitive logs, optional here.
- CKV_AWS_338: Retain logs for at least 1 year. Current retention is 7 days per requirements, so this does not apply.

aws_apigatewayv2_route.health_route and notes_route:
- CKV_AWS_309: Specify authorization type on routes. The API is for internal team use only, no authorization configured; this matters if security policy requires it.

Summary:
- Enable DynamoDB point in time recovery is recommended and matters.
- Customer-managed CMK encryption for DynamoDB is optional depending on data sensitivity.
- Lambda environment variable encryption and placing Lambda in a VPC are not necessary here.
- CloudWatch log group retention is set as requested (7 days), so longer retention finding does not apply.
- API Gateway routes have no authorization, which may be a security concern if internal tool needs access control.

REVISE: aws_dynamodb_table.notes point_in_time_recovery_enabled = true

REVISE: aws_dynamodb_table.notes point_in_time_recovery_enabled

Findings summary by resource:

aws_dynamodb_table.notes:
- CKV_AWS_28: Enable point in time recovery (backup). Matters for data durability; should be enabled.
- CKV_AWS_119: Use customer-managed KMS key for encryption. Optional depending on sensitivity; default AWS managed key is acceptable here.

aws_lambda_function.internal_notes_lambda:
- CKV_AWS_272: Lambda code signing validation not configured. Optional security best practice.
- CKV_AWS_116: Dead Letter Queue not configured. Optional for error handling.
- CKV_AWS_173: Lambda environment variable encryption. Not critical here as only table name is stored.
- CKV_AWS_115: Function-level concurrency limit not set. Optional.
- CKV_AWS_117: Lambda not inside a VPC. Not required for this design.
- CKV_AWS_50: X-Ray tracing not enabled. Optional observability feature.

aws_cloudwatch_log_group.lambda_log_group:
- CKV_AWS_158: Log group not encrypted with KMS. Optional depending on log sensitivity.
- CKV_AWS_338: Log retention less than 1 year (7 days). This matches requirements, so no change needed.

aws_apigatewayv2_route.health_route and notes_route:
- CKV_AWS_309: No authorization type specified on routes. Matters if security policy requires it; otherwise acceptable for internal tool.

No other attribute changes recommended.