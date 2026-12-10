This configuration consists entirely of resources that cost only with use, meaning there are no standing monthly charges. The API Gateway HTTP API, Lambda function, DynamoDB table (configured for pay-per-request), and CloudWatch Logs are all billed based on request volume, compute duration, and data storage. Because this is an internal notes tool with presumably low traffic, your estimated monthly bill will likely be near zero and easily covered by the AWS Free Tier. If usage were to grow significantly, the Lambda execution duration and DynamoDB read/write operations would move the bill the most.

**aws_dynamodb_table.notes**
* CKV_AWS_28: Asks for point-in-time recovery. Not strictly required for this basic internal tool design.
* CKV_AWS_119: Asks for a customer-managed KMS key. Default AWS-owned encryption is sufficient since no sensitive compliance needs were specified.

**aws_lambda_function.api_handler**
* CKV_AWS_272: Asks for code-signing. Overkill for a simple internal notes handler.
* CKV_AWS_116: Asks for a Dead Letter Queue (DLQ). Does not apply; the Lambda is invoked synchronously by API Gateway, whereas DLQs are for asynchronous invocations.
* CKV_AWS_115: Asks for a concurrency limit. Not necessary here, as the PAY_PER_REQUEST DynamoDB table will scale automatically with the Lambda.
* CKV_AWS_117: Asks to place the Lambda in a VPC. Does not apply; DynamoDB is accessed via public AWS endpoints, and a VPC would just add unnecessary NAT/Endpoint complexity.
* CKV_AWS_50: Asks for X-Ray tracing. Overkill for a single-function architecture.

**aws_cloudwatch_log_group.lambda_logs**
* CKV_AWS_158: Asks for KMS encryption on the log group. Default AWS encryption is fine for basic application logs.
* CKV_AWS_338: Asks for 1-year log retention. Does not apply; the requirements explicitly mandate 7 days.

**aws_apigatewayv2_route (get_health, post_notes)**
* CKV_AWS_309: Asks for an authorization type. While securing an internal tool matters, adding auth would require introducing new resources (like an authorizer or Cognito pool) which falls outside the provided design.