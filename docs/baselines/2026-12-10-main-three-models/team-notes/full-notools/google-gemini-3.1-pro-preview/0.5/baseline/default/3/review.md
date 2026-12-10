This configuration incurs no standing charges whether it is used or not. All provisioned resources—the API Gateway HTTP API, Lambda function, on-demand DynamoDB table, and CloudWatch Logs—cost only with use. Because this is an internal tool with presumably low traffic, the estimated monthly cost will be near zero. If usage were to increase significantly, the compute duration of the Lambda function and the total number of API Gateway requests would move the bill the most.

**aws_dynamodb_table.notes**
- CKV_AWS_28: Enable point-in-time recovery. Internal notes might not be mission-critical, but PITR is a good default.
- CKV_AWS_119: Use a customer-managed KMS key for encryption. AWS owned key is fine for internal non-sensitive notes.

**aws_lambda_function.notes_api**
- CKV_AWS_272: Enable code-signing. Overkill for a simple internal notes tool.
- CKV_AWS_116: Configure a Dead Letter Queue. This is a synchronous HTTP API backend, so a DLQ does not apply.
- CKV_AWS_173: Encrypt environment variables with a KMS key. The only variable is the table name, which is not a secret.
- CKV_AWS_115: Set a concurrent execution limit. Not strictly required unless throttling is a specific concern.
- CKV_AWS_117: Deploy the Lambda inside a VPC. DynamoDB is a public service, and there are no VPC resources being accessed.
- CKV_AWS_50: Enable X-Ray tracing. Good for debugging but not required.

**aws_cloudwatch_log_group.lambda_logs**
- CKV_AWS_158: Encrypt log group with a KMS key. AWS managed encryption is sufficient for basic Lambda logs.
- CKV_AWS_338: Retain logs for at least 1 year. The requirements explicitly state a 7-day retention.

**aws_apigatewayv2_stage.default**
- CKV_AWS_76: Enable access logging. Useful for auditing, but not strictly required.

**aws_apigatewayv2_route.get_health, aws_apigatewayv2_route.post_notes**
- CKV_AWS_309: Specify an authorization type. Internal tools often need auth, but the requirements don't specify an authorizer.

REVISE: aws_dynamodb_table.notes point_in_time_recovery { enabled = true }