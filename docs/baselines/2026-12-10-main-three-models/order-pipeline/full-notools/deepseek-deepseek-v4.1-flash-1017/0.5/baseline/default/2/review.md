No fixed monthly charge is created by this configuration: API Gateway REST, Lambda, SQS, DynamoDB on-demand, S3, and IAM are all usage-based here, and the 14-day CloudWatch log groups charge only for logs actually ingested/stored. Storage-like charges can accrue while idle once data exists—DynamoDB table data, S3 receipt objects, and retained CloudWatch logs—but there is no standing fee for the API, queues, functions, or bucket. At about 1 million requests/month, the largest driver is likely API Gateway REST request charges, followed by Lambda invocations/duration (especially the producer and reader per API request; the consumer runs per SQS batch) and then SQS requests, DynamoDB on-demand reads/writes/storage, S3 PUT/storage, and CloudWatch Logs ingestion/storage; without a cost-check tool, any dollar figure is an estimate.

REVISE: `aws_sqs_queue.orders` — set `sqs_managed_sse_enabled = true` (and the same on `aws_sqs_queue.orders_dlq`).

Grouped by resource:

**SQS — `orders` (line 34), `orders-dlq` (line 30)**
- CKV_AWS_27 (encryption): matters — the queue carries order payloads with customer data. One attribute, `sqs_managed_sse_enabled = true`, fixes both queues. This is the change above.

**DynamoDB — `orders` (line 47)**
- CKV_AWS_28 (PITR): matters for an order table; `point_in_time_recovery { enabled = true }` is a one-attribute fix. Recommend.
- CKV_AWS_119 (KMS CMK): does not apply — no KMS key is allowed here, and the table is already encrypted at rest with the AWS-owned key.

**CloudWatch log groups (lines 88, 93, 98)**
- CKV_AWS_158 (KMS encryption): does not apply — requires a KMS key, which is out of scope.
- CKV_AWS_338 (1-year retention): does not apply — 14 days is the explicit requirement.

**Lambda — producer/consumer/reader (lines 241, 259, 278)**
- CKV_AWS_272 (code signing): does not apply — no signing profile in scope.
- CKV_AWS_116 (DLQ): does not apply — the consumer's failures already land in `orders-dlq` via the SQS redrive policy; producer and reader are synchronous API invocations, not async.
- CKV_AWS_173 (env var encryption): does not apply — needs a KMS key, excluded.
- CKV_AWS_115 (reserved concurrency): optional; only matters if you want to cap blast radius. `reserved_concurrent_executions` is an attribute, but not needed at 1M req/month.
- CKV_AWS_117 (VPC): does not apply — VPC explicitly excluded.
- CKV_AWS_50 (X-Ray): optional observability; `tracing_config { mode = "Active" }` if you want it. Not required.

**API Gateway — stage/methods (lines 306, 329, 347, 391)**
- CKV_AWS_237 (create before destroy): already satisfied — the deployment has `lifecycle { create_before_destroy = true }`.
- CKV_AWS_59 (open access on POST/GET): does not apply — these are the public shop endpoints, `authorization = "NONE"` is intended.
- CKV_AWS_76 / CKV2_AWS_4 (access logging + level): matters for a public API; `access_log_settings` on the stage is an attribute fix. Recommend.
- CKV_AWS_120 (caching): does not matter at this volume; skip.
- CKV_AWS_73 (X-Ray): optional.
- CKV2_AWS_51 (client certificate): does not apply — public API, no mutual TLS.
- CKV2_AWS_29 (WAF): a real hardening gap, but it needs a new WAF resource, not an attribute change — out of scope for this pass.
- CKV2_AWS_53 (request validation): minor; a request validator on POST would help but is optional.

**S3 — `order-receipts` (line 62)**
- CKV2_AWS_62 (event notifications): does not apply — nothing consumes bucket events.
- CKV2_AWS_61 (lifecycle): worth adding to expire old receipts; lifecycle config is attribute-level. Optional.
- CKV_AWS_144 (cross-region replication): does not apply — single region.
- CKV_AWS_18 (access logging): optional.
- CKV_AWS_21 (versioning): optional; `versioning { enabled = true }` if you want receipt protection.
- CKV_AWS_145 (KMS encryption): does not apply — no KMS key allowed; SSE-S3 is already set.

Net: the two changes that matter and are single attributes are SQS encryption (the REVISE above) and DynamoDB PITR. The rest are either already satisfied, explicitly excluded by the requirements, or optional hardening.