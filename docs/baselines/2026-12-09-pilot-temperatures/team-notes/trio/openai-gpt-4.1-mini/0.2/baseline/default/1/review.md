aws_dynamodb_table.notes:
- Enable point-in-time recovery (backup): Does not matter for this internal notes tool, no explicit backup requirement.
- Use customer-managed KMS key for encryption: Does not matter, table holds internal notes, default AWS-managed encryption is acceptable.

aws_lambda_function.notes_handler:
- Configure code-signing validation: Does not matter, internal tool, no strict code integrity requirement.
- Configure Dead Letter Queue (DLQ): Does not matter, no explicit error handling requirement.
- Encrypt Lambda environment variables: Does not matter, environment variable only holds table name, no secrets.
- Configure function-level concurrent execution limit: Does not matter, no concurrency control needed.
- Configure Lambda inside a VPC: Does not matter, no VPC requirement stated.
- Enable X-Ray tracing: Does not matter, no tracing requirement.

aws_cloudwatch_log_group.lambda_log_group:
- Encrypt log group with KMS: Does not matter, logs are internal and retention is short.
- Retain logs for at least 1 year: Does not apply, requirement is 7 days retention, which is configured.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- Specify authorization type: Does not matter, usage is internal and no auth requirement stated.

aws_apigatewayv2_api.http_api:
- Enable Access Logging: Does not matter, no logging requirement stated.

No attribute change is needed given the requirements and design.