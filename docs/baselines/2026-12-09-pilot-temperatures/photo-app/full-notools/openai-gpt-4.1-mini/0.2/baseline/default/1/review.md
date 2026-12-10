The monthly cost includes a standing charge for the S3 bucket (minimal, mainly storage fees based on usage), and DynamoDB on-demand mode charges only occur with reads/writes, so cost depends on usage. API Gateway has a base charge per million requests plus data transfer, so cost scales with API calls. Lambda functions incur cost only when invoked, based on execution time and memory size; with small usage, this is likely low. The biggest cost driver at small load will be API Gateway requests and Lambda invocations, followed by DynamoDB read/write usage; S3 storage cost depends on photo volume stored. IAM roles and policies are free. The figures are estimates without exact usage data.

aws_dynamodb_table.photos:
- Enable point in time recovery (backup): matters to protect metadata and likes from accidental deletion or corruption.
- Use customer managed KMS key for encryption: matters for stronger control of sensitive metadata encryption.

aws_lambda_function.upload_photo, aws_lambda_function.browse_photos, aws_lambda_function.like_photo (all three have same findings):
- Runtime not deprecated: python3.9 is current, so no issue.
- Validate code-signing: matters for supply chain security of Lambda code.
- Configure Dead Letter Queue (DLQ): matters to handle failed executions reliably.
- Encrypt environment variables: matters since environment variables hold table and bucket names (not secrets), low risk but best practice.
- Set function-level concurrency limit: matters to prevent runaway costs or throttling.
- Configure Lambda inside a VPC: not mandatory for this design, no sensitive VPC-only resources accessed.
- Enable X-Ray tracing: matters for observability and debugging.

aws_api_gateway_rest_api.photoapp_api and related resources:
- Create before destroy lifecycle on deployment: already set, no issue.
- No open access to backend resources through API: authorization is NONE on all methods, this is open access, which matters and is a security risk.
- Enable API Gateway access logging: matters for audit and troubleshooting.
- Enable API Gateway caching: optional, can improve performance but not mandatory.
- Enable API Gateway X-Ray tracing: matters for observability.
- Define logging level on stage: matters for proper log verbosity.
- Use client certificate authentication: not mandatory, but recommended for mutual TLS.
- Protect public API Gateway with WAF: matters to protect from common web attacks.
- Validate API Gateway requests: no request validation configured, matters to prevent malformed or malicious inputs.

aws_s3_bucket.photo_storage:
- Enable event notifications: not mandatory, depends on app design; if no event-driven processing, can ignore.
- Configure lifecycle rules: matters to manage storage costs and data retention.
- Enable access logging: matters for audit and security.
- Enable cross-region replication: optional, depends on DR requirements; not mandatory here.
- Enable versioning: currently suspended, matters to enable for data protection and recovery.
- Use KMS encryption: currently AES256 (S3-managed keys), customer managed KMS recommended for stronger control but not mandatory if data sensitivity is low.

Summary:
- DynamoDB: enable point-in-time recovery and consider customer managed KMS key.
- Lambda: add code-signing validation, DLQ, concurrency limit, X-Ray tracing; environment variable encryption is low priority; VPC not required.
- API Gateway: add authorization (not NONE), enable access logging, X-Ray, logging level, request validation, consider WAF and client cert.
- S3: enable versioning, lifecycle, access logging; KMS CMK optional; event notifications optional.

No single attribute change fixes all, but enabling DynamoDB point-in-time recovery is a simple attribute change that matters.

REVISE: aws_dynamodb_table.photos point_in_time_recovery {
  enabled = true
}