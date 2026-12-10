REVISE: `aws_sqs_queue.orders` and `aws_sqs_queue.orders_dlq` — set `sqs_managed_sse_enabled = true` (SQS-managed SSE; no KMS key). The queues carry order payloads, including `customerId`, so encryption at rest matters.

**SQS (`sqs.tf`)**
- `CKV_AWS_27` at lines 1 and 5 — asks for SQS encryption. Matters; fix is the attribute above, not a customer-managed KMS key.

**API Gateway (`api.tf`)**
- `CKV_AWS_237` line 1 — create-before-destroy for API Gateway. Deployment already has it; REST API replacement is not critical here.
- `CKV_AWS_59` lines 23 and 49 — no open access to backend resources. Does not apply: this is a public web shop API and `authorization = "NONE"` is intentional.
- `CKV_AWS_76` line 103 — access logging. Useful for a public API, but not required by the brief and not a one-attribute fix.
- `CKV_AWS_120` line 103 — API Gateway caching. Does not apply: dynamic order reads at ~1M requests/month do not need cache.
- `CKV_AWS_73` line 103 — X-Ray tracing. Useful but not required; not a correctness or security gap.
- `CKV2_AWS_4` line 103 — stage logging level. Same as access logging; optional hardening, not required.
- `CKV2_AWS_51` line 103 — client certificate authentication. Does not apply to a browser-facing public API.
- `CKV2_AWS_53` lines 23 and 49 — request validation. Does not apply: handlers validate the POST body and GET requires the path parameter.
- `CKV2_AWS_29` line 103 — WAF on public API. Could be useful, but it is not in the brief and would be a new resource, not an attribute change.

**DynamoDB (`dynamodb.tf`)**
- `CKV_AWS_28` line 1 — point-in-time recovery. Matters for order data; enable PITR. This is a block addition, not the single attribute fix above.
- `CKV_AWS_119` line 1 — customer-managed KMS CMK. Does not apply: no KMS key is allowed, and DynamoDB is already encrypted at rest with AWS-owned keys.

**Lambda log groups (`lambda.tf` lines 21, 26, 31)**
- `CKV_AWS_158` — KMS encryption for log groups. Does not apply: no KMS key is allowed and these logs are not secret material.
- `CKV_AWS_338` — retain logs at least 1 year. Does not apply: the requirement explicitly says 14 days.

**Lambda functions (`lambda.tf` lines 38, 56, 75)**
- `CKV_AWS_272` — code signing. Does not apply: not required for this internal handler code.
- `CKV_AWS_116` — Lambda DLQ. Does not apply: create/get are synchronous API invocations, and the consumer already has the SQS DLQ.
- `CKV_AWS_173` — encrypt Lambda environment variables. Does not apply: no secrets are stored in env vars, and no KMS key is allowed.
- `CKV_AWS_115` — function-level concurrency limit. Does not apply at this volume; not needed for the stated design.
- `CKV_AWS_117` — Lambda in VPC. Does not apply: VPC is explicitly excluded.
- `CKV_AWS_50` — X-Ray tracing. Useful but not required; optional observability hardening.

**S3 (`s3.tf`)**
- `CKV2_AWS_62` line 5 — event notifications. Does not apply: the consumer writes receipts directly.
- `CKV_AWS_21` line 5 — versioning. Not needed: receipts are write-once by `orderId`.
- `CKV2_AWS_61` line 5 — lifecycle configuration. Cost cleanup only; not required.
- `CKV_AWS_18` line 5 — access logging. Not required for a private receipt bucket.
- `CKV_AWS_144` line 5 — cross-region replication. Does not apply: no cross-region requirement.
- `CKV_AWS_145` line 5 — KMS default encryption. Does not apply: no KMS key is allowed; SSE-S3 AES256 is already configured.

Only the SQS encryption finding is a one-attribute fix that matters. DynamoDB PITR is also worth adding, but it is a block-level change rather than the single attribute change called out above.