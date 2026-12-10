No fixed monthly fee is created by the API Gateway HTTP API, Lambda functions, CloudFront distribution, Cognito user pool, or on-demand DynamoDB table at zero usage; the charges that can accrue while idle are S3 object storage, DynamoDB stored data, and CloudWatch Logs storage for retained logs. Everything else is usage-based: API Gateway requests, Lambda invocations/duration, DynamoDB reads/writes, S3 PUT/GET and storage, CloudFront requests and outbound data transfer, Cognito MAU beyond any free tier, and CloudWatch Logs ingestion. At the stated small load, treat any dollar figure as an estimate without a pricing tool; the bill will most likely be dominated by CloudFront outbound data transfer for photo views, then S3 storage for originals, with Lambda/API Gateway/DynamoDB/Cognito/Logs minor unless traffic or log volume grows; the feed’s DynamoDB `Scan` can become a secondary cost as the table grows.

## DynamoDB — `aws_dynamodb_table.photos`
- **CKV_AWS_28 (PITR)** — asks for point-in-time recovery. **Matters.** This table is the only record of every photo and every like; there is no other copy. A bad deploy or a stray delete is unrecoverable today. It's a nested block (`point_in_time_recovery { enabled = true }`), not a plain argument, but it is a one-line addition on the resource you already have.
- **CKV_AWS_119 (customer-managed KMS CMK)** — does not apply. Photo metadata and like rows are not sensitive enough to justify a CMK plus its key policy and rotation overhead; the AWS-owned key already encrypts at rest.

## CloudFront — `aws_cloudfront_distribution.photos`
- **CKV_AWS_305 (default root object)** — does not apply. Nothing is served at `/`; every URL is an explicit `photos/{user}/{id}` key.
- **CKV_AWS_86 (access logging)** — worth having eventually, but it needs a separate log bucket and a `logging_config` block, so it is not an attribute fix. CloudWatch metrics cover the basics at this size.
- **CKV_AWS_310 (origin failover)** — does not apply. One S3 origin; there is no second origin to fail over to.
- **CKV_AWS_374 (geo restriction)** — does not apply. A photo-sharing app wants global reach.
- **CKV_AWS_174 (TLS 1.2+) and CKV2_AWS_42 (custom SSL certificate)** — cannot be satisfied as written. `cloudfront_default_certificate = true` fixes the protocol floor at TLS 1.0 and forbids `minimum_protocol_version`. Fixing this means an ACM certificate in us-east-1 plus an alias — a new resource, not an attribute.
- **CKV_AWS_68 / CKV2_AWS_47 (WAF, Log4j AMR rule)** — does not apply. There is no web ACL here, and a WAF on a static image CDN costs more than the rest of the stack at this scale.
- **CKV2_AWS_32 (response headers policy)** — optional hardening (HSTS, `X-Content-Type-Options`). New resource, not an attribute; skip unless you add a custom domain.

## CloudWatch log groups — `create_upload`, `list_photos`, `like_photo`
- **CKV_AWS_158 (KMS encryption)** — does not apply. These logs carry request IDs and error traces, no tokens or user content; a CMK adds cost and key-policy surface for nothing.
- **CKV_AWS_338 (1-year retention)** — 14 days is a deliberate, defensible choice for a small app. If you want it, `retention_in_days` is a single attribute per log group.

## Lambda functions — `create_upload`, `list_photos`, `like_photo`
- **CKV_AWS_272 (code signing)** — does not apply. Signing is for supply-chain control across many deployers; you build from `archive_file` in this module.
- **CKV_AWS_116 (DLQ)** — does not apply. All three functions are invoked synchronously by API Gateway, so a dead-letter queue would never receive anything.
- **CKV_AWS_173 (env var encryption)** — does not apply. The environment holds a table name, bucket name, and CDN domain — no secrets. Nothing to encrypt.
- **CKV_AWS_117 (VPC)** — does not apply, and would be actively harmful. Every dependency (DynamoDB, S3, CloudFront) is reached over AWS-managed endpoints; putting these functions in a VPC would require a NAT gateway to keep working.
- **CKV_AWS_115 (reserved concurrency)** — optional. `reserved_concurrent_executions` is a one-attribute change and caps blast radius and cost, but at small usage the account-level limit is not a real risk.
- **CKV_AWS_50 (X-Ray)** — optional. `tracing_config { mode = "Active" }` is one block; useful for debugging the like path, not required to launch.

## S3 — `aws_s3_bucket.photos`
- **CKV2_AWS_62 (event notifications)** — does not apply. Nothing consumes upload events; metadata is written by the create-upload function before the PUT.
- **CKV2_AWS_61 (lifecycle)** — matters mildly for cost. Abandoned presigned uploads and old originals accumulate forever. Needs `aws_s3_bucket_lifecycle_configuration`, a new resource.
- **CKV_AWS_18 (access logging)** — not needed. CloudFront access logs are the meaningful read trail; bucket-level logging would only duplicate them.
- **CKV_AWS_144 (cross-region replication)** — does not apply. Single-region small app; CRR doubles storage cost.
- **CKV_AWS_145 (KMS default encryption)** — does not apply. SSE-S3 is the default and is adequate for public-ish photos.
- **CKV_AWS_21 (versioning)** — matters mildly. Versioning protects against an overwrite or delete of an original; needs `aws_s3_bucket_versioning`, a new resource.

## API Gateway — `aws_apigatewayv2_stage.default`
- **CKV_AWS_76 (access logging)** — matters for debugging 401s and 5xxs, but it needs a log group plus `access_log_settings` on the stage. Not a single attribute.

REVISE: `aws_dynamodb_table.photos` — add `point_in_time_recovery { enabled = true }`. It is the one finding here where the data loss is real and the fix is a few lines on a resource you already have. Everything else on the list is either not applicable to this design or would require a new resource type to silence.