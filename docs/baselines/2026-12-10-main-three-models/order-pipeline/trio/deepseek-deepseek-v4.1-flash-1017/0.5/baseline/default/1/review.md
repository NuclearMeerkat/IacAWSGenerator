REVISE: aws_sqs_queue.orders and aws_sqs_queue.orders_dlq — set `sqs_managed_sse_enabled = true` (SSE-SQS, no CMK).

**CloudWatch log groups — create / consumer / get (lines 61/66/71)**
- CKV_AWS_158 KMS encryption: asks for a CMK on logs; does not apply — the request forbids a KMS key, and these are operational logs.
- CKV_AWS_338 1-year retention: does not apply — the requirement is 14 days; changing to 365 would violate it.

**SQS**
- `orders_dlq` CKV_AWS_27 encryption: matters if the DLQ can hold order payloads; use the same `sqs_managed_sse_enabled = true` attribute.
- `orders` CKV_AWS_27 encryption: matters; same attribute, no new KMS resource.

**DynamoDB `orders`**
- CKV_AWS_28 PITR: matters for order data; enable `point_in_time_recovery { enabled = true }` — a block change, not an attribute.
- CKV_AWS_119 CMK encryption: does not apply — no KMS key is allowed; DynamoDB default encryption covers at-rest.

**S3 `order-receipts`**
- CKV_AWS_145 KMS default encryption: does not apply — no KMS key is allowed; S3 default SSE-S3 is in place.
- CKV_AWS_18 access logging: optional; not required by this design.
- CKV_AWS_21 versioning: not required; receipts are write-once JSON.
- CKV2_AWS_61 lifecycle: not required; no retention policy stated.
- CKV_AWS_144 cross-region replication: not applicable; would be a new resource and was not requested.
- CKV2_AWS_62 event notifications: not needed; nothing consumes bucket events.

**Lambda functions — create / consumer / get (lines 200/221/243)**
- CKV_AWS_272 code signing: not required; no signing pipeline is specified.
- CKV_AWS_116 DLQ: consumer already has the SQS DLQ via the event source mapping; create/get are synchronous API handlers, so a Lambda DLQ is not applicable.
- CKV_AWS_173 env var encryption: does not apply — would need a KMS key; env vars are queue URL/table/bucket names, not secrets.
- CKV_AWS_115 reserved concurrency: not required for small usage; no downstream throttling need stated.
- CKV_AWS_117 VPC: explicitly excluded by the request; not applicable.
- CKV_AWS_50 X-Ray: optional observability; not required.

**API Gateway**
- Line 273 CKV_AWS_237 create-before-destroy: the deployment already sets `create_before_destroy = true`; no action needed for this design.
- POST/GET methods lines 293/309 CKV_AWS_59 open access: these are intended public web-shop endpoints; not a one-attribute fix. If order lookup is sensitive, add auth separately.
- POST/GET methods lines 293/309 CKV2_AWS_53 request validation: not needed; the create handler validates the JSON body.
- Stage line 369 CKV_AWS_76 access logging: optional; not required.
- Stage CKV_AWS_120 caching: not needed at ~1M requests/month.
- Stage CKV_AWS_73 X-Ray: optional.
- Stage CKV2_AWS_4 logging level: tied to access logging; optional.
- Stage CKV2_AWS_51 client certificate: not applicable to public clients.
- Stage CKV2_AWS_29 WAF: not requested; would be a new resource.