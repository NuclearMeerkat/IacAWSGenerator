There are no fixed monthly standing charges in this configuration: API Gateway REST API, Lambda, SQS (including `orders-dlq`), DynamoDB on-demand, S3, IAM, and CloudWatch Logs are all usage-based; S3 receipt storage and CloudWatch Logs storage do accrue monthly charges for retained data even without new requests, but those scale with stored bytes rather than a flat idle fee. At about 1M requests/month, the biggest movers are likely API Gateway REST API request charges plus Lambda invocations/duration, with the consumer path also adding SQS receive/delete, DynamoDB writes, and S3 PUTs per order, and GET adding DynamoDB reads plus API response data transfer; any dollar figures here would be estimates without a cost tool, and no VPC, NAT gateway, KMS key, or CloudFront is present.

REVISE: `aws_sqs_queue.orders` and `aws_sqs_queue.orders_dlq` — set `sqs_managed_sse_enabled = true`.

## API Gateway
- `CKV_AWS_237` create-before-destroy: asks for lifecycle protection on API Gateway; the deployment already has `create_before_destroy`, and the REST API itself does not need it. Not material.
- `CKV_AWS_59` open backend access on POST/GET: asks for authorization; this is a public web shop and no auth was requested. Does not apply.
- `CKV_AWS_76` / `CKV2_AWS_4` access logging and logging level: asks for stage access logs; useful but not required by the design and needs a log destination. Optional.
- `CKV_AWS_120` API caching: asks for stage caching; unnecessary at ~1M requests/month and adds cost. Does not apply.
- `CKV_AWS_73` X-Ray on stage: asks for tracing; optional observability, not required. Does not apply.
- `CKV2_AWS_51` client certificate auth: asks for backend mTLS client certs; not relevant to a public REST API fronting Lambda. Does not apply.
- `CKV2_AWS_53` request validation: asks for API Gateway request models/validators; POST body is validated in the Lambda and GET requires `{id}`. Optional.
- `CKV2_AWS_29` WAF: asks for WAF on public API; would add a new resource type and was not requested. Does not apply.

## DynamoDB
- `CKV_AWS_28` point-in-time recovery: asks for PITR backups; this matters for order data. Enable `point_in_time_recovery`.
- `CKV_AWS_119` customer-managed KMS key: asks for a CMK; DynamoDB is encrypted at rest with AWS-owned keys, and a KMS key is explicitly excluded. Does not apply.

## CloudWatch Log Groups
- `CKV_AWS_158` KMS log encryption: asks for a CMK on log groups; no KMS key is allowed and CloudWatch logs are encrypted by default. Does not apply.
- `CKV_AWS_338` 1-year retention: asks for at least 1 year; the requirement is explicitly 14 days. Do not change.

## Lambda Functions
- `CKV_AWS_272` code signing: asks for Lambda code-signing validation; no signing profile was requested. Does not apply.
- `CKV_AWS_116` Lambda DLQ: asks for an async-invocation DLQ; producer and reader are synchronous, and the consumer already has the SQS DLQ. Does not apply.
- `CKV_AWS_173` env-var KMS encryption: asks for KMS on environment variables; the variables are non-secret names/URLs and no KMS key is allowed. Does not apply.
- `CKV_AWS_115` reserved concurrency: asks for a function-level concurrency limit; not needed at this volume. Optional.
- `CKV_AWS_117` VPC placement: asks for VPC; explicitly excluded by the design. Does not apply.
- `CKV_AWS_50` X-Ray tracing: asks for tracing; optional observability, not required. Does not apply.

## SQS
- `CKV_AWS_27` encryption at rest: asks for queue encryption; order payloads can contain customer data, so enable SSE-SQS on both `orders` and `orders-dlq`. This is the material fix.

## S3
- `CKV2_AWS_62` event notifications: asks for bucket event notifications; nothing consumes receipt events. Does not apply.
- `CKV_AWS_21` versioning: asks for bucket versioning; receipts are write-once JSON and versioning was not requested. Optional.
- `CKV_AWS_18` access logging: asks for S3 access logs; optional and not required. Does not apply.
- `CKV2_AWS_61` lifecycle configuration: asks for lifecycle rules; no retention/transition policy was requested. Optional.
- `CKV_AWS_144` cross-region replication: asks for replication; single-region design with no DR requirement. Does not apply.
- `CKV_AWS_145` KMS default encryption: asks for KMS; SSE-S3 `AES256` is intended and a KMS key is explicitly excluded. Does not apply.