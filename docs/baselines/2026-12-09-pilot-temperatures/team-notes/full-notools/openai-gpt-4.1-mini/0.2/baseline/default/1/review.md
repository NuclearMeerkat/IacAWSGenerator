The monthly cost includes a standing charge for the HTTP API (priced per million requests and data transfer), the DynamoDB table with on-demand billing charged only per read/write request, the Lambda function charged by invocation count, duration, and memory size, and CloudWatch Logs for the Lambda with a small cost for data ingestion and storage (retained 7 days). The IAM role and policies incur no direct cost. The biggest cost driver at small usage will be Lambda invocations and DynamoDB on-demand requests. API Gateway charges per million requests will be minor unless traffic is high. CloudWatch Logs costs are low with 7-day retention. Overall, the bill mainly depends on Lambda execution and DynamoDB request volume.

aws_dynamodb_table.notes:
- Enable point in time recovery (backup): Does not matter for this small internal notes tool, no backup requirement stated.
- Use customer-managed KMS key for encryption: Does not matter, table holds internal notes, no sensitive data stated.

aws_lambda_function.notes_handler:
- Configure code-signing validation: Does not matter for this internal tool, no strict code integrity requirement stated.
- Configure Dead Letter Queue (DLQ): Does not matter, no mention of needing retries or failure handling.
- Encrypt Lambda environment variables: Does not matter, environment variable only has table name, no secrets.
- Configure function-level concurrent execution limit: Does not matter, usage is small, no concurrency control stated.
- Configure Lambda inside a VPC: Does not matter, no VPC requirement stated.
- Enable X-Ray tracing: Does not matter, no tracing requirement stated.

aws_cloudwatch_log_group.lambda_log_group:
- Encrypt log group with KMS: Does not matter, logs are internal and retention is short.
- Retain logs for at least 1 year: Does not matter, requirement is 7 days retention only.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- Specify authorization type: Does not matter, this is an internal notes tool, no auth requirement stated.

aws_apigatewayv2_api.http_api:
- Enable Access Logging: Does not matter, no logging requirement stated.

No attribute changes needed. All findings are advisory but do not apply given the stated design and requirements.