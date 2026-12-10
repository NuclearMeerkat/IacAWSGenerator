REVISE: `aws_apigatewayv2_route.notes` — set `authorization_type = "AWS_IAM"` so `POST /notes` is not an open write endpoint.

**`aws_dynamodb_table.notes`**
- CKV_AWS_28 PITR: asks for point-in-time recovery. Optional backup hardening for note data; not required by the stated design.
- CKV_AWS_119 CMK: asks for a customer-managed KMS key. Does not apply; DynamoDB is encrypted at rest by default and no CMK requirement was given.

**`aws_cloudwatch_log_group.lambda`**
- CKV_AWS_158 KMS: asks for KMS encryption of the log group. Does not apply; these are operational Lambda logs, not a secret store.
- CKV_AWS_338 1-year retention: asks for at least 1 year. Does not apply; the requirement explicitly says 7 days, so changing it would violate the design.

**`aws_lambda_function.notes`**
- CKV_AWS_272 code signing: asks for code-signing validation. Does not apply; no signing pipeline or requirement was given.
- CKV_AWS_116 DLQ: asks for a dead-letter queue. Does not apply; API Gateway invokes this Lambda synchronously, so async DLQ semantics do not fit.
- CKV_AWS_173 env var encryption: asks for KMS encryption of environment variables. Does not apply; the only variable is `TABLE_NAME`, not a secret.
- CKV_AWS_115 reserved concurrency: asks for a function-level concurrency limit. Does not apply; this is an internal low-volume tool with no concurrency requirement.
- CKV_AWS_117 VPC: asks for VPC placement. Does not apply; the function uses no private VPC resources.
- CKV_AWS_50 X-Ray: asks for tracing. Optional observability, not required for this internal tool.

**`aws_apigatewayv2_route.health`**
- CKV_AWS_309 authorization type: asks for explicit route authorization. Does not matter here; a health endpoint is non-sensitive and commonly unauthenticated.

**`aws_apigatewayv2_route.notes`**
- CKV_AWS_309 authorization type: asks for explicit route authorization. Matters; `POST /notes` is a write endpoint. Set `authorization_type = "AWS_IAM"`; callers must sign requests.

**`aws_apigatewayv2_stage.default`**
- CKV_AWS_76 access logging: asks for API access logs. Optional for this internal tool; adding it needs a log destination, so it is not a one-attribute fix.