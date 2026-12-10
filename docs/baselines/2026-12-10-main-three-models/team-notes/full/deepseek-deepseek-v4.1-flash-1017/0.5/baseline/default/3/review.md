No fixed monthly charge is created by this configuration: the HTTP API, Lambda, on-demand DynamoDB table, and log group have no idle/hourly fee as configured, so “charged whether or not used” is effectively none; DynamoDB storage for retained notes and CloudWatch Logs storage for retained logs accrue only while data exists. Costs that scale with use are API Gateway HTTP API requests, Lambda invocations and duration, DynamoDB writes from `POST /notes` (and any reads if added), CloudWatch Logs ingestion, and any data transfer out. At the stated internal load the bill would be driven most by request volume to `POST /notes` and Lambda duration/memory; the health route is negligible, and exact monthly figures are estimates unless a cost tool supplied real prices.

REVISE: `aws_apigatewayv2_route.health` and `aws_apigatewayv2_route.notes` — set `authorization_type = "AWS_IAM"` (same attribute on both routes; the HTTP API has no authorizer today, so anyone who learns the URL can POST to the notes table).

**aws_dynamodb_table.notes (line 28)**
- CKV_AWS_28 PITR: asks for point-in-time recovery. It's a nested `point_in_time_recovery` block, not an attribute, and for an internal notes table with no stated recovery objective it's a nice-to-have, not a gap that matters here.
- CKV_AWS_119 CMK encryption: asks for a customer-managed KMS key. The table holds internal notes, not regulated data; AWS-owned encryption at rest already applies. Does not apply — adding a CMK plus key policy and rotation is cost and operational surface for no gain.

**aws_cloudwatch_log_group.lambda (line 43)**
- CKV_AWS_158 KMS log encryption: asks for a CMK on the log group. Logs are Lambda platform output for an internal tool; AWS-managed encryption is sufficient. Does not apply.
- CKV_AWS_338 one-year retention: asks for ≥365 days. This directly contradicts the stated requirement of 7 days, and 7 is set correctly. Does not apply — the requirement wins.

**aws_lambda_function.notes (line 112)**
- CKV_AWS_272 code signing: asks for a signing config. No signing profile or artifact pipeline exists in this design; it would require new resources. Does not apply.
- CKV_AWS_116 DLQ: asks for a dead-letter queue. This function is invoked synchronously by API Gateway, so there are no failed async events to capture. Does not apply.
- CKV_AWS_173 env var encryption: asks for a KMS key on environment variables. The only variable is `NOTES_TABLE`, a table name, not a secret. Does not apply — and no secret should be invented to justify it.
- CKV_AWS_115 reserved concurrency: asks for a function-level concurrency limit. Low-volume internal tool; a limit here mainly risks throttling the health check. Not needed.
- CKV_AWS_117 VPC placement: asks for VPC config. The function talks only to DynamoDB and API Gateway, both reachable over AWS endpoints; putting it in a VPC would add subnets and a NAT gateway for no security benefit. Does not apply.
- CKV_AWS_50 X-Ray tracing: asks for active tracing. Useful for debugging but not a correctness or exposure issue for an internal tool; optional.

**aws_apigatewayv2_route.health / .notes (lines 155, 161)**
- CKV_AWS_309 route authorization: asks for an authorization type. This one matters — it is the only finding that changes who can reach the data. `authorization_type = "AWS_IAM"` on both routes closes it with an attribute change and no new resources; callers then sign with SigV4, which is reasonable for a team-internal tool.

**aws_apigatewayv2_stage.default (line 167)**
- CKV_AWS_76 access logging: asks for stage access logs. It would require a separate log group resource (and its own retention), and the requirement scopes logging to the Lambda's group. Low value for an internal tool; skip rather than add a resource to silence the check.

Everything else in the configuration matches the request: HTTP API with the two routes and `$default` auto-deploy stage, Python 3.12, on-demand `notes` table with `noteId` hash key, IAM policy limited to `GetItem`/`PutItem` on that table ARN plus its own log group, and 7-day retention set explicitly.