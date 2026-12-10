**aws_dynamodb_table.notes**
* CKV_AWS_28: Asks for point-in-time recovery; recommended to prevent accidental data loss for the notes.
* CKV_AWS_119: Asks for a customer-managed KMS key; does not apply as default AWS-owned encryption is sufficient for standard internal notes.

**aws_lambda_function.notes_api**
* CKV_AWS_272: Asks for code-signing; does not apply as it is overkill for a simple internal tool.
* CKV_AWS_116: Asks for a Dead Letter Queue; does not apply because API Gateway invokes the Lambda synchronously.
* CKV_AWS_115: Asks for a concurrency limit; does not apply unless you need to strictly throttle the API.
* CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply as DynamoDB is accessed via the AWS public network.
* CKV_AWS_50: Asks for X-Ray tracing; helpful for debugging but not strictly required for this design.

**aws_cloudwatch_log_group.lambda_logs**
* CKV_AWS_158: Asks for KMS encryption; does not apply as default AWS encryption is fine here.
* CKV_AWS_338: Asks for 1-year log retention; does not apply because the requirements explicitly specify 7 days.

**aws_apigatewayv2_route.get_health / post_notes**
* CKV_AWS_309: Asks for an authorization type; matters for securing the API, but implementing it requires adding an authorizer resource which is beyond a simple attribute change.

**aws_apigatewayv2_stage.default**
* CKV_AWS_76: Asks for access logging; matters for observability, but requires creating a new CloudWatch log group resource.