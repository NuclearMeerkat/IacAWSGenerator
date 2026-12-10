There are no fixed idle monthly fees in this configuration: API Gateway REST, Lambda, SQS, DynamoDB on-demand, S3, IAM, and CloudWatch Logs are usage-based, though S3 storage, DynamoDB storage, and retained CloudWatch logs accrue while data exists even with no traffic. At about 1M requests/month, the biggest movers are estimated to be API Gateway REST request charges plus S3 PUT requests for receipts if every order writes one, followed by Lambda invocations/duration, SQS send/receive/delete requests, DynamoDB on-demand reads/writes, and CloudWatch Logs ingestion/storage; exact dollar figures are estimates without a cost tool. No VPC, NAT gateway, KMS key, or CloudFront is present, so none of those add cost.

## SQS (`aws_sqs_queue.orders`, `orders_dlq` — lines 41, 45)
- **CKV_AWS_27 (encryption at rest)** — SQS has encrypted all messages at rest with SSE by default since 2023; `sqs_managed_sse_enabled` exists as an argument if you want it explicit, but the queue is not actually unencrypted. No change needed; a CMK is out of scope by your own constraint.

## DynamoDB (`aws_dynamodb_table.orders` — line 58)
- **CKV_AWS_28 (point-in-time recovery)** — this one matters. Order records are the system of record and there is currently no backup of any kind; a bad consumer deploy or an accidental delete is unrecoverable. Fix is `point_in_time_recovery { enabled = true }`, which is a nested block, not an attribute, so it is not a one-attribute change.
- **CKV_AWS_119 (customer-managed CMK)** — does not apply. You excluded KMS keys; the table is already encrypted with an AWS-owned key, which is adequate for order data at this scale.

## CloudWatch log groups (lines 230, 235, 240)
- **CKV_AWS_158 (KMS encryption)** — does not apply. No KMS key allowed, and Lambda log output here is request metadata, not secrets.
- **CKV_AWS_338 (retain ≥ 1 year)** — does not apply. Your requirement is explicitly 14 days; the config matches the requirement, and the check is a generic policy default.

## Lambda functions (lines 249, 267, 286 — ingest, consumer, read)
- **CKV_AWS_117 (VPC)** — does not apply. You explicitly excluded VPC and NAT; all three functions reach only AWS public APIs, so a VPC would add cost and cold-start latency for nothing.
- **CKV_AWS_116 (Lambda DLQ)** — does not apply. The consumer's failure path is already covered by the queue redrive policy (`maxReceiveCount = 3` → `orders-dlq`); ingest and read are synchronous API integrations where a Lambda DLQ would never fire.
- **CKV_AWS_173 (env var encryption)** — does not apply. The environment holds a queue URL, a table name, and a bucket name — no secrets to encrypt.
- **CKV_AWS_115 (reserved concurrency)** — does not apply at ~1M requests/month. Pinning concurrency on the consumer would cap throughput and is more likely to cause throttling than to protect anything.
- **CKV_AWS_272 (code signing)** — does not apply. There is no signing profile or CI signing step in this design; adding one is a new resource, not a fix.
- **CKV_AWS_50 (X-Ray tracing)** — optional, not a defect. `tracing_config` is a block; worth adding later if you need to debug latency across API Gateway → SQS → consumer, but nothing here is broken without it.

## API Gateway deployment (line 314)
- **CKV_AWS_237 (create_before_destroy)** — false positive. `lifecycle { create_before_destroy = true }` is already set on `aws_api_gateway_deployment.orders_api`.

## API Gateway methods (lines 334, 350)
- **CKV_AWS_59 (open access to back-end)** — does not apply. This is a public web shop; `authorization = "NONE"` on `POST /orders` and `GET /orders/{id}` is the intended design, and the integrations are `AWS_PROXY` to Lambdas, not open passthrough to a backend.
- **CKV2_AWS_53 (request validation)** — does not apply. `POST /orders` validates and rejects non-JSON-object bodies in `handler_ingest.py`; `GET /orders/{id}` has only a path parameter, which the handler also checks.

## API Gateway stage (line 390)
- **CKV_AWS_76 / CKV2_AWS_4 (access logging, logging level)** — reasonable but not required. Worth adding if you need per-request audit of the public endpoint; it is a new log group plus a stage attribute, not a correctness fix.
- **CKV_AWS_73 (X-Ray on stage)** — optional, same as the Lambda tracing note.
- **CKV_AWS_120 (caching)** — does not apply. At 1M requests/month, a cache cluster costs far more than the DynamoDB reads it would save, and `GET /orders/{id}` is a single-key lookup.
- **CKV2_AWS_51 (client certificate)** — does not apply. Client certs authenticate a backend caller; this API is called by browsers.
- **CKV2_AWS_29 (WAF)** — out of scope. A public endpoint can benefit from WAF rate limiting, but you did not ask for it and it is an added resource with a monthly cost.

## S3 (`aws_s3_bucket.receipts` — line 73)
- **CKV_AWS_145 (KMS default encryption)** — does not apply. No CMK allowed; the bucket is encrypted with SSE-S3 by default, which is fine for JSON receipts.
- **CKV_AWS_144 (cross-region replication)** — does not apply. Single-region design, and receipts are regenerable from the order record.
- **CKV2_AWS_62 (event notifications)** — does not apply. Nothing consumes bucket events in this design.
- **CKV_AWS_18 (access logging)** — optional. Useful for audit, but it requires a second bucket; not needed for the stated requirements.
- **CKV_AWS_21 (versioning)** and **CKV2_AWS_61 (lifecycle)** — optional. Receipts are written once under `receipts/{orderId}.json` and never overwritten, so versioning buys little; a lifecycle expiry rule is a cost decision you have not asked for.

## One thing the findings do not catch
`aws_sqs_queue.orders` uses the default 30-second visibility timeout while the consumer's Lambda timeout is also 30 seconds. A batch that runs long will have its messages become visible again mid-processing, causing duplicate writes and spurious redrives to `orders-dlq`. Set `visibility_timeout_seconds` on the queue to at least six times the consumer timeout (e.g. 180) — that is the change I would make first, ahead of anything in the list above.