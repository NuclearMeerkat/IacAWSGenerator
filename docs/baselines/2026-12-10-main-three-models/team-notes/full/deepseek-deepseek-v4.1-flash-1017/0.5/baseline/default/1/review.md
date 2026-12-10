No fixed monthly charge is created by the HTTP API, Lambda function, Lambda permission, IAM role/policy, or DynamoDB on-demand table; IAM and the permission are free. Charges that continue while idle are storage-based: DynamoDB table storage per GB-month and CloudWatch Logs bytes retained, capped by the requested 7-day retention. Usage-only charges are API Gateway HTTP API requests, Lambda invocations/duration, DynamoDB read/write requests, CloudWatch Logs ingestion, and any data transfer out. With no request volume in the requirements, the bill is an estimate; at a small internal load it should be low (likely a few dollars/month or less), dominated by log ingestion/storage and DynamoDB storage, while at higher traffic Lambda duration/invocations, API Gateway requests, and DynamoDB writes would move it most. No cost-check tool was run, so treat dollar figures as estimates.

## DynamoDB `aws_dynamodb_table.notes` (main.tf:33)

- **CKV_AWS_28 (PITR)** — asks for point-in-time recovery. Worth doing: the table holds user-written notes and PITR is cheap insurance against a bad delete. `point_in_time_recovery { enabled = true }`. Not the blocker, but I'd take it.
- **CKV_AWS_119 (customer-managed CMK)** — does not apply. Internal notes, no regulatory key-custody requirement; the AWS-owned key already encrypts at rest. Adding a CMK adds key policy and rotation work for nothing.

## `aws_cloudwatch_log_group.lambda` (main.tf:56)

- **CKV_AWS_158 (KMS-encrypted log group)** — does not apply. These are invocation logs for an internal tool, no secrets or PII flowing through them.
- **CKV_AWS_338 (retain ≥ 1 year)** — does not apply. You specified 7 days; the check's default is simply wrong for this design. Keep `retention_in_days = 7`.

## `aws_lambda_function.notes` (main.tf:112)

- **CKV_AWS_272 (code signing)** — does not apply. Single internal deploy pipeline, no third-party artifact supply chain.
- **CKV_AWS_116 (DLQ)** — does not apply. API Gateway invokes this function synchronously; a DLQ only catches async invocation failures.
- **CKV_AWS_173 (KMS for env vars)** — does not apply. The only variable is `TABLE_NAME`, which is not a secret.
- **CKV_AWS_115 (reserved concurrency)** — does not apply at this scale. It caps blast radius, but an internal notes tool doesn't need a concurrency ceiling to be correct.
- **CKV_AWS_117 (VPC)** — does not apply, and would be actively harmful. Putting the function in a VPC means adding a NAT gateway or DynamoDB interface endpoint just to reach the table — cost and failure modes for no security gain here.
- **CKV_AWS_50 (X-Ray)** — optional. Nice for debugging route latency later; not required for the tool to be correct.

## `aws_apigatewayv2_route.health` / `.notes` (main.tf:157, 163)

- **CKV_AWS_309 (route authorization)** — this one matters. Both routes are unauthenticated, so the `$default` stage URL is a public read/write endpoint for your notes. The handler also trusts a client-supplied `noteId`, so an open endpoint means anyone can overwrite an existing note by guessing its id.

## `aws_apigatewayv2_stage.default` (main.tf:169)

- **CKV_AWS_76 (access logging)** — worth having for an internal API, but it is not a one-attribute fix: it needs a destination log group plus `access_log_settings` on the stage. Treat it as a follow-up, not a blocker.

REVISE: `aws_apigatewayv2_route` — set `authorization_type = "AWS_IAM"` on both the `health` and `notes` routes (callers then sign with SigV4; if you'd rather use your team IdP, a JWT authorizer is the alternative, but that is a new resource).

Two things outside the findings, since they affect the same handler: `noteId` should be server-generated on create rather than taken from the payload, and `dynamodb:Query`/`UpdateItem` are granted but never used — `GetItem` and `PutItem` alone match what the code does.