**DynamoDB table `aws_dynamodb_table.notes`**
- CKV_AWS_28: Asks for point-in-time recovery; good for backups but not strictly required for a basic internal tool.
- CKV_AWS_119: Asks for a customer-managed KMS key; does not apply as the default AWS-owned key is sufficient for non-sensitive internal notes.

**Lambda function `aws_lambda_function.notes_lambda`**
- CKV_AWS_272: Asks for code-signing; overkill for a simple internal tool.
- CKV_AWS_116: Asks for a Dead Letter Queue (DLQ); does not apply because API Gateway invokes the Lambda synchronously.
- CKV_AWS_173: Asks for KMS encryption for environment variables; does not apply as the `TABLE_NAME` variable is not a secret.
- CKV_AWS_115: Asks for a concurrency limit; not required for this design.
- CKV_AWS_117: Asks to put the Lambda in a VPC; does not apply as it only accesses DynamoDB, which is reachable without a VPC.
- CKV_AWS_50: Asks for X-Ray tracing; helpful for debugging but not required.

**CloudWatch Log Group `aws_cloudwatch_log_group.lambda_log_group`**
- CKV_AWS_158: Asks for KMS encryption; overkill for basic Lambda execution logs.
- CKV_AWS_338: Asks for 1-year retention; does not apply as the requirements explicitly specify 7 days.

**API Gateway `aws_apigatewayv2_stage.default` and routes**
- CKV_AWS_76: Asks for access logging; would require creating a new log group resource, which is out of scope.
- CKV_AWS_309: Asks for route authorization; adding an authorizer requires new resources, which is out of scope for this simple internal API.