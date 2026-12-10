The standing charges come from the HTTP API Gateway (charged per million requests) and the CloudWatch Log Group (active while retaining logs). The single Python 3.12 Lambda itself does not incur a monthly charge just by existing but costs scale with actual invocation count, duration, and memory allocated — the usage described (GET /health and POST /notes) triggers Lambda and DynamoDB read/write operations, both billed per-use. The DynamoDB table pricing is pay-per-request, so monthly cost depends directly on the number of reads and writes the notes service executes. Among these, the DynamoDB on-demand usage will most move the bill based on traffic volume since database operations are typically costlier per operation than API Gateway requests or Lambda invocations at moderate scale. Lambda logs with 7-day retention add a minimal fixed cost depending on log volume, which is likely small given usage described. Overall, DynamoDB read/write capacity consumption dominates variable monthly cost.

Grouped findings by resource with notes:

aws_dynamodb_table.notes:
- Enable point-in-time recovery (backup): Not specified, backup could be useful but not strictly required for internal notes; depends on data criticality. Design allows adding it.
- Use KMS customer managed key for encryption instead of default AWS managed key: Not required by prompt. Depends on data sensitivity. Default encryption is still present.

aws_lambda_function.notes_lambda:
- Configure code-signing validation: Not in design, usually for higher security needs, internal utility less critical.
- Configure Dead Letter Queue (DLQ): Not required, would provide error handling but design is minimal.
- Encrypt Lambda env variables: Environment variable holds DynamoDB table name only, low sensitivity, not critical here.
- Configure function-level concurrency limit: Not required, depends on traffic & cost control needs.
- Configure Lambda inside a VPC: No VPC required nor described in design, and not strictly needed.
- Enable Lambda X-Ray tracing: Adds observability, not a strict requirement.

aws_cloudwatch_log_group.lambda_log_group:
- Encrypt log group by KMS: No KMS key defined, not strictly needed for internal logs, depends on compliance.
- Retain logs at least one year: Design specifies 7 days, which meets prompt, so no change.

aws_apigatewayv2_route.get_health and aws_apigatewayv2_route.post_notes:
- Specify authorization type: No auth specified, and usage is internal. However, routes require explicit authorization setting. Adding authorization type to "NONE" explicitly may clear findings.

Summary:
- DynamoDB PITR and CMK encryption are recommended but optional for internal with possibly no sensitive data.
- Lambda signing, DLQ, concurrency, VPC, X-Ray tracing are optional improvements.
- CloudWatch encryption is optional.
- Log retention is compliant at 7 days per prompt.
- API Gateway routes missing explicit authorization type; adding authorization = "NONE" is harmless and silences findings.

No attribute change alone could fully address DynamoDB PITR or customer KMS encryption.

REVISE: aws_apigatewayv2_route.get_health authorization_type
REVISE: aws_apigatewayv2_route.post_notes authorization_type