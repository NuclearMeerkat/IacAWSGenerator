REVISE: `aws_apigatewayv2_route.notes` — set `authorization_type = "AWS_IAM"`.

**DynamoDB `aws_dynamodb_table.notes`**
- CKV_AWS_28 PITR: Optional for this internal notes tool; if the notes are meant to be durable, enable `point_in_time_recovery`, but it is not required by the stated design.
- CKV_AWS_119 CMK: Does not apply; default DynamoDB encryption at rest is sufficient for internal notes unless you have a CMK compliance requirement.

**CloudWatch log group `aws_cloudwatch_log_group.lambda`**
- CKV_AWS_158 KMS encryption: Does not apply; the handler does not log note content, and this is an operational log group.
- CKV_AWS_338 1-year retention: Does not apply; the requirement explicitly says 7 days.

**Lambda `aws_lambda_function.notes`**
- CKV_AWS_272 code signing: Does not apply; no signed-artifact requirement for an internal tool.
- CKV_AWS_116 DLQ: Does not apply; API Gateway invokes this Lambda synchronously, so an async DLQ is not the right control.
- CKV_AWS_173 env var encryption: Does not apply; `NOTES_TABLE` is a table name, not a secret.
- CKV_AWS_115 reserved concurrency: Does not apply; no concurrency/cost cap requirement, and it can cause throttling.
- CKV_AWS_117 VPC: Does not apply; the function only needs DynamoDB and CloudWatch via AWS APIs.
- CKV_AWS_50 X-Ray: Optional; useful for tracing but not required by this design.

**API Gateway routes/stage**
- CKV_AWS_309 on `GET /health`: Does not matter; a read-only health route can stay anonymous for probes.
- CKV_AWS_309 on `POST /notes`: Matters; the write route should not be anonymous. Set `authorization_type = "AWS_IAM"` on that route.
- CKV_AWS_76 access logging: Not required for this internal tool; useful for audit, but not needed to meet the stated requirements.