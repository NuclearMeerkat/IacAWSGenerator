The standing monthly charges come from the HTTP API Gateway (a fixed monthly fee in eu-central-1), the DynamoDB table (charged per read/write request and storage, but no fixed cost), the Lambda function (charged per invocation, compute time, and allocated memory, so only cost with use), and the CloudWatch Logs group (minimal fixed cost for the log group and storage, retention set to 7 days). The IAM roles and policies have no direct cost. The biggest cost driver at small load will be the number of DynamoDB read/write requests and Lambda invocations, as both are usage-based. API Gateway has a small fixed monthly charge plus per million requests, so the request volume also influences cost. Storage for DynamoDB and logs is likely minimal at small scale.

aws_dynamodb_table.notes:
- Enable point in time recovery (backup): Does not matter for this design, internal notes with small usage and no specified backup requirement.
- Use customer-managed KMS key encryption: Does not matter, table holds internal notes, no sensitive data specified.

aws_lambda_function.notes_handler:
- Validate code-signing configuration: Does not matter, no code-signing required by design.
- Configure Dead Letter Queue (DLQ): Does not matter for this small internal tool.
- Encrypt Lambda environment variables: Does not matter, environment variable is just table name, no secret.
- Set function-level concurrent execution limit: Does not matter, small usage expected.
- Configure Lambda inside a VPC: Does not matter, no VPC requirement.
- Enable X-Ray tracing: Does not matter, not requested.

aws_cloudwatch_log_group.lambda_log_group:
- Ensure CloudWatch Log Group encryption by KMS: Does not matter, logs are internal and retention is short.
- Retain logs for at least 1 year: Does not matter, 7 days retention is per requirements.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- Specify authorization type: Does not matter, internal tool with no auth specified.

aws_apigatewayv2_api.http_api:
- Enable Access Logging: Does not matter, no logging requirement specified.

No single attribute change is required to fix any finding that matters.

No REVISE.