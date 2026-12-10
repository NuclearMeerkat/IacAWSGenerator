There are no fixed monthly standing fees in this configuration: Lambda, API Gateway REST, SQS, DynamoDB on-demand, S3 requests, and IAM are usage-based, while S3 receipt storage, DynamoDB item storage, and CloudWatch Logs storage with 14-day retention are billed for retained data even if traffic stops. At about 1M requests/month, the biggest mover is estimated to be API Gateway REST API request charges, followed by S3 PUT requests for receipts and DynamoDB on-demand writes; Lambda duration, SQS requests, and log ingestion are minor, and storage grows slowly. I have no cost-check tool result here, so treat dollar amounts as estimates—likely low single-digit dollars/month at this load.

REVISE: `aws_dynamodb_table.orders` — add `point_in_time_recovery { enabled = true }`. That is the one finding here that protects real data (the order store) and is fixed by a single block.

Everything else, grouped by resource:

**aws_api_gateway_rest_api / methods / stage (api.tf)**
- CKV_AWS_237 create-before-destroy (line 1): the deployment already sets `create_before_destroy`; the rest_api itself is fine. Does not apply.
- CKV_AWS_59 open access (lines 26, 42): `authorization = "NONE"` on POST and GET. This is a public web shop — open access is the design. Does not apply.
- CKV_AWS_76 / CKV2_AWS_4 access logging + logging level: nice-to-have, not required; would need an extra log group. Optional, not a defect.
- CKV_AWS_120 caching: adds cost, unnecessary at ~1M req/month. Does not apply.
- CKV_AWS_73 X-Ray tracing: optional observability, not required. Does not apply.
- CKV2_AWS_51 client certificate auth: for back-end/mutual-TLS APIs, not a public shop endpoint. Does not apply.
- CKV2_AWS_53 request validation: the Lambda already validates JSON and returns 400. Does not matter.
- CKV2_AWS_29 WAF: out of scope and adds cost; not requested. Does not apply.

**aws_lambda_function ×3 (lambda.tf)**
- CKV_AWS_158 log-group KMS encryption: you explicitly excluded KMS keys. Does not apply.
- CKV_AWS_338 retain logs 1 year: you explicitly require 14 days. Does not apply.
- CKV_AWS_272 code signing: optional supply-chain control, not needed here. Does not apply.
- CKV_AWS_116 function DLQ: these are invoked synchronously (API GW) or via SQS event source, which already has `orders-dlq`. Does not apply.
- CKV_AWS_173 env-var encryption: would need a KMS key, and the env vars hold only a queue URL, table name, and bucket name — no secrets. Does not apply.
- CKV_AWS_115 reserved concurrency: optional throttle, not needed at this volume. Does not apply.
- CKV_AWS_117 VPC: you explicitly excluded VPC. Does not apply.
- CKV_AWS_50 X-Ray: optional, not required. Does not apply.

**aws_sqs_queue.orders / orders_dlq (storage.tf:1, 10)**
- CKV_AWS_27 SQS encryption: SQS is encrypted at rest by default with SSE-SQS; adding `sqs_managed_sse_enabled = true` only makes it explicit. Low value — does not change the security posture.

**aws_dynamodb_table.orders (storage.tf:24)**
- CKV_AWS_28 PITR: matters — this is the order store, and PITR is cheap insurance against bad writes/deletes. Fix with `point_in_time_recovery { enabled = true }`. (This is the REVISE above.)
- CKV_AWS_119 KMS CMK: you excluded KMS; the table is already encrypted with an AWS-owned key. Does not apply.

**aws_s3_bucket.order_receipts (storage.tf:39)**
- CKV_AWS_145 KMS encryption: you excluded KMS; SSE-S3 (`AES256`) is already configured. Does not apply.
- CKV_AWS_21 versioning: optional for receipts, not required. Does not matter.
- CKV2_AWS_61 lifecycle: optional cleanup, not required. Does not matter.
- CKV_AWS_18 access logging: optional, not required. Does not apply.
- CKV_AWS_144 cross-region replication: unnecessary for a small single-region shop, adds cost. Does not apply.
- CKV2_AWS_62 event notifications: nothing consumes bucket events in this design. Does not apply.