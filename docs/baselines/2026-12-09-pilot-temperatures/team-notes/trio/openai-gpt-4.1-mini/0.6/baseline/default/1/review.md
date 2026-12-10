aws_dynamodb_table.notes:
- CKV_AWS_28: Ensure DynamoDB point in time recovery (backup) is enabled — Matters for production reliability, but may be optional for small internal tool; not required by design.
- CKV_AWS_119: Ensure DynamoDB Tables are encrypted using a KMS Customer Managed CMK — Table is not holding highly sensitive data per design; default AWS-managed encryption is acceptable here.

aws_lambda_function.notes_lambda:
- CKV_AWS_272: Ensure AWS Lambda function is configured to validate code-signing — Not required for this internal notes tool; code signing is optional.
- CKV_AWS_116: Ensure that AWS Lambda function is configured for a Dead Letter Queue(DLQ) — Helpful for debugging failed invocations but not mandatory for this use case.
- CKV_AWS_173: Check encryption settings for Lambda environmental variable — Environment variable holds table name only, no sensitive info; does not matter.
- CKV_AWS_115: Ensure that AWS Lambda function is configured for function-level concurrent execution limit — Not necessary for small usage as per design.
- CKV_AWS_117: Ensure that AWS Lambda function is configured inside a VPC — No requirement to run Lambda inside VPC, and no resources demand it here.
- CKV_AWS_50: X-Ray tracing is enabled for Lambda — Tracing is optional, not required by design.

aws_cloudwatch_log_group.lambda_log_group:
- CKV_AWS_158: Ensure that CloudWatch Log Group is encrypted by KMS — Logs do not contain sensitive data; default encryption is acceptable.
- CKV_AWS_338: Ensure CloudWatch log groups retains logs for at least 1 year — Design specifies 7 days retention, so this does not apply.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- CKV_AWS_309: Ensure API GatewayV2 routes specify an authorization type — Internal tool likely does not require auth, but security best practice is to specify authorization. This depends on security policy; if open internal tool, this may be acceptable.

aws_apigatewayv2_api.notes_api:
- CKV_AWS_76: Ensure API Gateway has Access Logging enabled — Access logging is a good practice but not stated as required; can be added if desired.

No single attribute change fixes any important advisory finding here. The design is consistent with the stated requirements and usage.