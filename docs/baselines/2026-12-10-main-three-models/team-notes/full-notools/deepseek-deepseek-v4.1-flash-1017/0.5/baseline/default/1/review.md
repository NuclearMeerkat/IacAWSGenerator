None of the configured AWS resources has a standing monthly charge at zero use: IAM, the HTTP API/stage/routes, the Lambda function, the on-demand DynamoDB table, and the log-group name itself are free when idle. Charges arise only with use: API Gateway HTTP API requests, Lambda invocations and duration, DynamoDB on-demand read/write request units plus table storage, CloudWatch Logs ingestion and 7-day retention storage, and any data transfer. At the stated internal load the biggest bill movers are likely Lambda invocation/duration and API Gateway request charges, with DynamoDB writes and log storage secondary; the exact monthly total is an estimate because no request volume, payload size, or Lambda duration was given and no cost tool supplied real prices.

REVISE: `aws_apigatewayv2_route.notes` — set `authorization_type = "AWS_IAM"`; the unauthenticated `POST /notes` is the finding that matters. Clients will need to sign requests.

**aws_dynamodb_table.notes**
- CKV_AWS_28 PITR: asks for point-in-time recovery; not required by the stated design, but worth enabling if notes are hard to recreate — `point_in_time_recovery { enabled = true }`.
- CKV_AWS_119 CMK: asks for a customer-managed KMS key; does not apply — default AWS-owned encryption is adequate for this internal table, and a CMK adds key-management overhead without changing table access.

**aws_cloudwatch_log_group.lambda**
- CKV_AWS_158 KMS: asks for CMK encryption; does not apply — the logs do not hold secrets and CloudWatch encrypts at rest by default.
- CKV_AWS_338 1-year retention: does not apply — 7 days is the explicit requirement.

**aws_lambda_function.notes**
- CKV_AWS_272 code signing: does not apply — no code-signing requirement for this internal function.
- CKV_AWS_116 DLQ: does not apply — API Gateway invokes synchronously, so the async DLQ pattern is not in play.
- CKV_AWS_173 env var encryption: does not apply — only `TABLE_NAME` is set, not a secret.
- CKV_AWS_115 reserved concurrency: does not apply — no need to cap concurrency here; it could cause avoidable throttling.
- CKV_AWS_117 VPC: does not apply — no VPC resources, and DynamoDB is reached via the AWS endpoint; VPC adds NAT/endpoint complexity.
- CKV_AWS_50 X-Ray: optional — not required for this design; enable only if tracing is wanted.

**aws_apigatewayv2_route.health**
- CKV_AWS_309 authorization type: does not matter — unauthenticated `GET /health` is normal and exposes no data.

**aws_apigatewayv2_route.notes**
- CKV_AWS_309 authorization type: matters — unauthenticated `POST /notes` lets anyone with the URL write notes; set `authorization_type = "AWS_IAM"`.

**aws_apigatewayv2_stage.default**
- CKV_AWS_76 access logging: not required for this internal tool; optional audit improvement, and not a one-attribute fix because it needs a destination log group and format.