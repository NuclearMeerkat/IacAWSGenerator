**aws_dynamodb_table.notes**
- CKV_AWS_28: Asks for point-in-time recovery; unnecessary for a basic internal notes table unless accidental deletion is a major concern.
- CKV_AWS_119: Asks for a customer-managed KMS key; the default AWS-owned key is sufficient since the table holds no highly sensitive data.

**aws_lambda_function.api_handler**
- CKV_AWS_272: Asks for code-signing validation; overkill for a simple internal tool.
- CKV_AWS_116: Asks for a Dead Letter Queue; does not apply because API Gateway invokes the Lambda synchronously.
- CKV_AWS_173: Asks for environment variable encryption; does not apply because the table name is not a secret.
- CKV_AWS_115: Asks for a concurrent execution limit; not required for this design.
- CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply as there are no private VPC resources to access.
- CKV_AWS_50: Asks for X-Ray tracing; not requested for this architecture.

**aws_cloudwatch_log_group.lambda_logs**
- CKV_AWS_158: Asks for KMS encryption on the log group; default encryption is fine for basic application logs.
- CKV_AWS_338: Asks for 1-year log retention; does not apply because the requirements explicitly specify 7 days.

**aws_apigatewayv2_api.http_api / aws_apigatewayv2_stage.default**
- CKV_AWS_76: Asks for access logging; not required by the design.

**aws_apigatewayv2_route.get_health / aws_apigatewayv2_route.post_notes**
- CKV_AWS_309: Asks for an authorization type on the routes; does not apply as no specific authentication mechanism was requested for this internal tool.