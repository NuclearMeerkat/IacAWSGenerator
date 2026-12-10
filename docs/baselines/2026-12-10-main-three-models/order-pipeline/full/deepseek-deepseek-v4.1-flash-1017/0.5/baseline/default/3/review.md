No `REVISE:` applies: this configuration has no fixed monthly standing charge that runs whether or not it is used—API Gateway REST, Lambda, SQS, DynamoDB on-demand, S3, IAM, and CloudWatch log groups are pay-per-use here, and the `prod` stage has no API Gateway cache. Charges begin with requests, invocations, messages, stored items/objects, and log ingestion/storage; the DLQ only costs when messages fail/redrive. At about 1M requests/month, the bill is dominated by per-use charges: API Gateway REST requests, Lambda invocations/duration for three functions, SQS send/receive/delete requests, DynamoDB on-demand writes/reads, S3 PUTs for one receipt per order plus storage, and CloudWatch Logs ingestion/storage. The biggest movers are likely S3 PUT request volume for receipts and CloudWatch Logs if logging is verbose, with API Gateway and Lambda close behind; all dollar figures are estimates because no cost tool or price check was provided.

REVISE: `aws_sqs_queue.orders` (and `aws_sqs_queue.orders_dlq`) — set `sqs_managed_sse_enabled = true`.

## API Gateway (`api.tf`)
- **CKV_AWS_237 create-before-destroy** — the deployment already sets `create_before_destroy`; the finding points at the REST API resource, which has no such argument. Nothing to change.
- **CKV_AWS_59 open access (lines 26, 42)** — anonymous POST/GET is the design of a public shop; adding an authorizer would break it. Does not apply.
- **CKV_AWS_76 / CKV2_AWS_4 access logging** — worth having on a public endpoint, but it needs a log group plus `access_log_settings` on the stage, not a single attribute. Optional, not required by the brief.
- **CKV_AWS_120 caching** — at ~0.4 req/s caching is pure cost. Skip.
- **CKV_AWS_73 / CKV_AWS_50 X-Ray** — observability nicety only; not required.
- **CKV2_AWS_51 client certificate** — that check targets HTTP backends behind the API; a Lambda proxy integration has no client cert. Does not apply.
- **CKV2_AWS_29 WAF** — a WAFv2 ACL is a new resource type and adds cost; out of scope for this design.
- **CKV2_AWS_53 request validation** — the POST handler already rejects non-JSON and non-object bodies with 400; a model + validator would be new resources for no behavioural gain. Skip.

## DynamoDB (`dynamodb.tf`)
- **CKV_AWS_28 point-in-time recovery** — this one matters: the table is the only copy of live orders. It is a nested block (`point_in_time_recovery { enabled = true }`), not an attribute, so it is not the REVISE item, but I would add it.
- **CKV_AWS_119 customer-managed CMK** — a KMS key is explicitly excluded; the table is encrypted with an AWS-owned key by default. Does not apply.

## Lambda (`lambda.tf`, all three functions)
- **CKV_AWS_272 code signing** — no signing profile or signing job exists in this design; not needed for a normal deploy pipeline.
- **CKV_AWS_116 Lambda DLQ** — the post and get functions are invoked synchronously by API Gateway, and the consumer is driven by SQS which already has `orders-dlq` with `maxReceiveCount = 3`. Does not apply.
- **CKV_AWS_173 env var encryption** — would require a KMS key, which is excluded; the environment holds only a queue URL, table name and bucket name, no secrets. Does not apply.
- **CKV_AWS_115 reserved concurrency** — at ~1M requests/month there is no concurrency pressure, and reserving would only risk throttling. Skip.
- **CKV_AWS_117 VPC** — explicitly excluded by the brief. Does not apply.
- **CKV_AWS_50 X-Ray** — optional tracing, not required.

## CloudWatch logs (`logs.tf`)
- **CKV_AWS_158 KMS encryption** — requires a KMS key, explicitly excluded. Does not apply.
- **CKV_AWS_338 one-year retention** — the brief specifies 14 days, and 14 days is what is set. Deliberate; does not apply.

## SQS (`sqs.tf`)
- **CKV_AWS_27 encryption (both queues)** — this matters: order payloads sit in the queue, and `sqs_managed_sse_enabled = true` is a single argument on each queue, free, and needs no KMS key. This is the change worth making.

## S3 (`s3.tf`)
- **CKV2_AWS_62 event notifications** — nothing consumes bucket events. Does not apply.
- **CKV2_AWS_61 lifecycle** — receipts accumulate forever; a lifecycle rule to expire them is reasonable housekeeping, but it is a block and not required. Optional.
- **CKV_AWS_18 access logging** — audit value only, and it needs a second bucket. Optional.
- **CKV_AWS_144 cross-region replication** — single-region design. Does not apply.
- **CKV_AWS_21 versioning** — receipts are keyed by `orderId` and written once; versioning adds little. Optional.
- **CKV_AWS_145 KMS default encryption** — a CMK is excluded; SSE-S3 (`AES256`) is already set and the consumer sends `ServerSideEncryption=AES256` on each put. Does not apply.

Net: one attribute change (SQS managed encryption) plus, if you want it, the DynamoDB PITR block. Everything else is either a deliberate design choice or would require a resource the brief rules out.