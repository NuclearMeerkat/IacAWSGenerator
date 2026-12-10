aws_dynamodb_table.notes:
- Enable point in time recovery (backup): Does not matter for this internal notes tool with no backup requirement stated.
- Use customer-managed KMS key for encryption: Does not matter; table holds internal notes, no sensitive data specified.

aws_lambda_function.notes_lambda:
- Validate code-signing: Does not matter; no code-signing requirement stated.
- Configure Dead Letter Queue (DLQ): Does not matter; no DLQ requirement.
- Encrypt Lambda environment variables: Does not matter; environment variable is just table name, no secret.
- Set function-level concurrent execution limit: Does not matter; no concurrency limit requirement.
- Configure Lambda inside a VPC: Does not matter; no VPC requirement.
- Enable X-Ray tracing: Does not matter; no tracing requirement.

aws_cloudwatch_log_group.lambda_log_group:
- Encrypt log group with KMS: Does not matter; logs are internal and retention is only 7 days.
- Retain logs for at least 1 year: Does not matter; requirement is 7 days retention only.

aws_apigatewayv2_route.health_route and aws_apigatewayv2_route.notes_route:
- Specify authorization type: Does not matter; usage is internal and no authorization requirement stated.

No attribute changes needed for compliance with stated requirements.