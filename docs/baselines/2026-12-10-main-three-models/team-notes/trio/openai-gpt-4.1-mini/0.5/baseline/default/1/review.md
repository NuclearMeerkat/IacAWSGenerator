Findings grouped by resource:

aws_dynamodb_table.notes:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled. Does not matter for this design; no backup requirement stated.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK. Does not matter for this design; no sensitive data stated and default AWS encryption is acceptable.

aws_lambda_function.notes_handler:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing. Does not matter; no code-signing requirement.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ). Does not matter; no DLQ requirement.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable. Does not matter; environment variable is only table name, not sensitive.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit. Does not matter; no concurrency limit requirement.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC. Does not matter; no VPC requirement.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda. Does not matter; no tracing requirement.

aws_cloudwatch_log_group.lambda_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS. Does not matter; logs retention is set and no sensitive logs stated.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year. Does not matter; requirement is 7 days retention, which is met.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- CKV_AWS_309: Ensure API GatewayV2 routes specify an authorization type. Does not matter; no authorization requirement stated for internal notes tool.

Summary: None of the findings require changes to meet the stated requirements.

No attribute change proposed.