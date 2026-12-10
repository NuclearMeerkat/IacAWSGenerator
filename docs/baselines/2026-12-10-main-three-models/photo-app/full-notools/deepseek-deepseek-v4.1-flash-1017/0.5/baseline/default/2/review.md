The configuration has no fixed monthly fee for the Cognito user pool/app client, HTTP API, Lambda functions, DynamoDB on-demand table, CloudFront distribution, IAM roles, or empty CloudWatch log groups. Charges that accrue even without requests are storage-based: S3 originals stored in the bucket, DynamoDB table/index storage for metadata and likes, and CloudWatch Logs retained for 14 days. Usage-based charges are API Gateway HTTP API requests, Lambda invocations and GB-seconds, DynamoDB read/write request units, S3 PUT/GET and data transfer, CloudFront requests and egress for photo views, Cognito MAU beyond the free tier, and CloudWatch Logs ingestion. At the stated small load, the biggest bill mover is likely CloudFront data transfer from people browsing photos, followed by S3 storage as originals accumulate; Lambda, API Gateway, and DynamoDB should be minor. No cost tool supplied real prices here, so any dollar figure would be an estimate.

REVISE: `aws_dynamodb_table.photos` — add `point_in_time_recovery { enabled = true }`.

Grouped by resource:

**API Gateway (`api.tf`)**
- CKV_AWS_76 access logging: matters for a public API (abuse tracing, debugging), but it needs a log group plus an `access_log_settings` block on the stage — not a single-attribute fix. Worth doing.

**CloudFront (`cloudfront.tf`)**
- CKV_AWS_305 default root object: does not apply — the origin serves photo objects by key, there is no index document.
- CKV_AWS_86 access logging: optional; standard logs are nice at scale but not essential for a small launch.
- CKV_AWS_310 origin failover: does not apply — one S3 origin, no failover target.
- CKV_AWS_374 geo restriction: does not apply — global photo app with no geo policy.
- CKV_AWS_174 TLS 1.2: the default CloudFront cert already negotiates TLS 1.2+; setting `minimum_protocol_version` is minor hardening, not urgent.
- CKV_AWS_68 WAF: matters for a public app, but requires a web ACL resource, not an attribute change.
- CKV2_AWS_42 custom SSL cert: does not apply — default cert is fine for a small launch.
- CKV2_AWS_32 response headers policy: nice-to-have security headers, not required.
- CKV2_AWS_47 WAFv2 AMR: does not apply — no WAF is attached.

**DynamoDB (`dynamodb.tf`)**
- CKV_AWS_28 PITR: matters — protects photo metadata and like counts from accidental loss; fixed by the attribute above.
- CKV_AWS_119 CMK encryption: does not apply — AWS-managed key is fine for non-sensitive metadata.

**CloudWatch log groups (`lambda.tf`)**
- CKV_AWS_158 KMS encryption: does not apply — logs hold request IDs and errors, not secrets.
- CKV_AWS_338 one-year retention: 14 days is reasonable for a small app; not required.

**Lambda (`lambda.tf`)**
- CKV_AWS_272 code signing: not needed for this app.
- CKV_AWS_116 DLQ: does not apply — these are synchronous API handlers, not async invocations.
- CKV_AWS_173 env var encryption: does not apply — env vars are bucket/table names, no secrets.
- CKV_AWS_115 reserved concurrency: optional cost guard, not required at small scale.
- CKV_AWS_117 VPC: does not apply — no VPC, functions call public AWS APIs.
- CKV_AWS_50 X-Ray: optional observability, not required.

**S3 (`storage.tf`)**
- CKV2_AWS_62 event notifications: does not apply — no downstream processing pipeline.
- CKV2_AWS_61 lifecycle: optional cost control, not required.
- CKV_AWS_18 access logging: optional.
- CKV_AWS_144 cross-region replication: does not apply — small single-region app.
- CKV_AWS_21 versioning: nice-to-have against overwrites, not required.
- CKV_AWS_145 KMS encryption: does not apply — SSE-S3 AES256 is sufficient for photos.