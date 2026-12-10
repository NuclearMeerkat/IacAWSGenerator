aws_dynamodb_table.notes:
- CKV_AWS_28: Enable point in time recovery (backup). This helps recovery from accidental data loss but is not explicitly required here.
- CKV_AWS_119: Use customer-managed KMS key for encryption. The table holds internal notes, which may be sensitive, so this matters for better security.

aws_lambda_function.notes_handler:
- CKV_AWS_272: Validate code-signing. Not required for this internal notes tool.
- CKV_AWS_116: Configure Dead Letter Queue (DLQ). Useful for debugging failures but not mandatory.
- CKV_AWS_173: Encrypt Lambda environment variables. The environment variable TABLE_NAME is not sensitive; this does not matter.
- CKV_AWS_115: Configure function-level concurrent execution limit. Not required for small usage.
- CKV_AWS_117: Run Lambda inside a VPC. Not required here.
- CKV_AWS_50: Enable X-Ray tracing. Optional for observability, not required.

aws_cloudwatch_log_group.lambda_log_group:
- CKV_AWS_158: Encrypt log group with KMS. Logs may contain sensitive info; enabling encryption matters.
- CKV_AWS_338: Retain logs at least 1 year. Requirement is 7 days, so does not apply.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- CKV_AWS_309: Specify an authorization type. The API is internal notes tool, but no auth is configured; this matters for security.

Summary:
- DynamoDB table should use a customer-managed KMS key for encryption.
- CloudWatch log group should enable encryption.
- API Gateway routes should specify an authorization type.
- Point in time recovery on DynamoDB is recommended but optional.
- Other findings do not apply or are optional.

REVISE: aws_dynamodb_table.notes attribute "sse_specification" to enable CMK encryption (customer managed key)
REVISE: aws_cloudwatch_log_group.lambda_log_group attribute "kms_key_id" to enable encryption