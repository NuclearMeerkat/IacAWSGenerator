In this configuration, there are no resources that incur a standing charge whether or not they are used. The API Gateway HTTP API, Lambda function, DynamoDB table (configured for on-demand billing), and CloudWatch Logs all cost only with use. Because this is an internal tool, the overall traffic is expected to be low, meaning your monthly cost will likely fall entirely within the AWS Free Tier. If usage scales up, the volume of API requests and the Lambda execution duration will be the factors that move your estimated bill the most.

**aws_dynamodb_table.notes**
* CKV_AWS_28: Asks for point-in-time recovery; recommended to protect the notes data from accidental deletion or corruption.
* CKV_AWS_119: Asks for a customer-managed KMS key; AWS-owned encryption is sufficient for this internal tool.

**aws_cloudwatch_log_group.lambda_logs**
* CKV_AWS_158: Asks for KMS encryption; default encryption is fine for basic Lambda logs.
* CKV_AWS_338: Asks for 1-year retention; does not apply as the requirements explicitly specify 7 days.

**aws_lambda_function.notes_lambda**
* CKV_AWS_272: Asks for code-signing; unnecessary complexity for a basic internal Lambda.
* CKV_AWS_116: Asks for a Dead Letter Queue; does not apply as API Gateway invokes the function synchronously.
* CKV_AWS_115: Asks for a concurrency limit; not required for this design.
* CKV_AWS_117: Asks for VPC deployment; not needed since DynamoDB is accessible over the AWS public network.
* CKV_AWS_50: Asks for X-Ray tracing; optional and not requested.

**aws_apigatewayv2_stage.default**
* CKV_AWS_76: Asks for access logging; optional but helpful for debugging, though not strictly required by the prompt.

**aws_apigatewayv2_route.get_health** & **aws_apigatewayv2_route.post_notes**
* CKV_AWS_309: Asks for an authorization type; while good practice, the requirements do not specify an auth mechanism for this internal tool.