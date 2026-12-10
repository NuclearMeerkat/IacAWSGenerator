REVISE: aws_dynamodb_table.notes — add `point_in_time_recovery { enabled = true }`.

**aws_dynamodb_table.notes**
- CKV_AWS_28 (PITR): Matters — enable point-in-time recovery; this is the only data store and the fix is one attribute.
- CKV_AWS_119 (customer-managed KMS CMK): Does not apply — default DynamoDB encryption is sufficient for internal notes; no CMK requirement.

**aws_cloudwatch_log_group.lambda**
- CKV_AWS_158 (KMS log encryption): Does not apply — default log encryption is fine; the handler does not log secrets.
- CKV_AWS_338 (1-year retention): Does not apply — the requirement is explicitly 7 days; keep `retention_in_days = 7`.

**aws_lambda_function.notes**
- CKV_AWS_272 (code signing): Does not apply — no signed-artifact pipeline for this internal tool.
- CKV_AWS_116 (DLQ): Does not apply — API Gateway invokes synchronously; DLQ is for async invocations.
- CKV_AWS_173 (env var encryption): Does not apply — `TABLE_NAME` is not a secret.
- CKV_AWS_115 (reserved concurrency): Does not apply — low-volume internal tool; no need to cap.
- CKV_AWS_117 (VPC): Does not apply — the function only needs DynamoDB; VPC would add NAT/gateway complexity.
- CKV_AWS_50 (X-Ray): Does not apply — not required for this internal tool.

**aws_apigatewayv2_route.health / aws_apigatewayv2_route.notes**
- CKV_AWS_309 (authorization type): Matters if the API is reachable beyond the team — the routes are unauthenticated. The attribute-only fix is `authorization_type = "AWS_IAM"` on both routes, but that changes clients to SigV4 signing.