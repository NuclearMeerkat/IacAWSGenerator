In this configuration, there are no resources that charge a flat fee whether or not they are used. The API Gateway (HTTP API), Lambda function, DynamoDB table (set to on-demand), and CloudWatch Log group all cost only with use. Because this is an internal tool, your estimated monthly bill will likely be near zero and easily fit within the AWS Free Tier. If traffic were to increase significantly, the API Gateway request volume and DynamoDB read/write operations would move the estimated bill the most.

**aws_dynamodb_table.notes**
- CKV_AWS_28: Asks for point-in-time recovery; not required for this design.
- CKV_AWS_119: Asks for a customer-managed KMS key; not required for this design.

**aws_cloudwatch_log_group.lambda_logs**
- CKV_AWS_158: Asks for KMS encryption; not required for this design.
- CKV_AWS_338: Asks for 1-year log retention; the design specifically requires 7 days.

**aws_lambda_function.notes_lambda**
- CKV_AWS_272: Asks for code signing; not required for this design.
- CKV_AWS_116: Asks for a Dead Letter Queue; not required for this design.
- CKV_AWS_115: Asks for a concurrency limit; not required for this design.
- CKV_AWS_117: Asks to deploy the Lambda in a VPC; not required for this design.
- CKV_AWS_50: Asks for X-Ray tracing; not required for this design.

**aws_apigatewayv2_route.get_health**
- CKV_AWS_309: Asks for an authorization type; not required for this internal tool design.

**aws_apigatewayv2_route.post_notes**
- CKV_AWS_309: Asks for an authorization type; not required for this internal tool design.

**aws_apigatewayv2_stage.default**
- CKV_AWS_76: Asks for access logging; not required for this design.