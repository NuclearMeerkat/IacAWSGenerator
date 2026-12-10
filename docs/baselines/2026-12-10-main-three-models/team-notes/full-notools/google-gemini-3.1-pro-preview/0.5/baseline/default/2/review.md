In this configuration, there are no resources that incur a standing charge whether used or not; the entire setup is fully serverless. You will only be charged with use for the HTTP API Gateway (per request), the Lambda function (per request and compute duration), the DynamoDB table (per read/write request unit and storage), and CloudWatch Logs (per GB ingested and stored). Because the requirements state this is an internal notes tool, the expected load is very low, meaning your estimated monthly bill will likely be near zero and easily covered by the AWS Free Tier. If usage were to scale up unexpectedly, the Lambda compute duration and API Gateway request volumes would be the primary factors that move the bill the most.

**aws_dynamodb_table.notes**
REVISE: aws_dynamodb_table.notes point_in_time_recovery { enabled = true }
- CKV_AWS_28: Asks for point-in-time recovery, which matters for restoring accidentally deleted notes.
- CKV_AWS_119: Asks for a customer-managed KMS key, which does not matter as the default AWS-owned key is sufficient for an internal notes table.

**aws_lambda_function.notes_api**
- CKV_AWS_272: Asks for code-signing, which does not matter for this basic internal tool.
- CKV_AWS_116: Asks for a Dead Letter Queue, which does not apply because API Gateway triggers the Lambda synchronously.
- CKV_AWS_173: Asks to encrypt environment variables with a CMK, which does not matter because the table name is not a secret.
- CKV_AWS_115: Asks for a concurrency limit, which does not matter here as default account limits are acceptable.
- CKV_AWS_117: Asks to place the Lambda in a VPC, which does not apply because it only accesses DynamoDB (a public AWS service).
- CKV_AWS_50: Asks for X-Ray tracing, which does not matter for this simple single-Lambda architecture.

**aws_cloudwatch_log_group.lambda_logs**
- CKV_AWS_158: Asks for KMS encryption on logs, which does not matter as default encryption is fine for these logs.
- CKV_AWS_338: Asks for 1-year log retention, which does not apply because the requirements explicitly specify 7 days.

**aws_apigatewayv2_route.get_health** & **aws_apigatewayv2_route.post_notes**
- CKV_AWS_309: Asks for an authorization type on routes, which does not matter here as no auth mechanism was requested for this internal tool.

**aws_apigatewayv2_stage.default**
- CKV_AWS_76: Asks for API Gateway access logging, which matters for debugging and monitoring API usage. (Requires defining an `access_log_settings` block and an additional log group).