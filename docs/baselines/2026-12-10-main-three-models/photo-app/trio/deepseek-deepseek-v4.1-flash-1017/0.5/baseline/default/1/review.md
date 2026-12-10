REVISE: `aws_dynamodb_table.photos` — add `point_in_time_recovery { enabled = true }`. Photo metadata and like records are the only copy of user data here, and there is no backup today; this is a single block on the existing table.

## API Gateway (`api.tf:63`)
- **CKV_AWS_76 access logging** — wants stage access logs. Matters for debugging and abuse tracing, but it needs a log group resource, not a one-attribute change. Worth adding once you're past launch.

## CloudFront (`cloudfront.tf:8`)
- **CKV_AWS_305 default root object** — not applicable. The CDN serves explicit object keys from the API, there is no directory index to serve.
- **CKV_AWS_86 access logging** — useful for traffic analysis, but needs a separate log bucket. Defer.
- **CKV_AWS_310 origin failover** — not applicable. One S3 origin, no secondary to fail over to.
- **CKV_AWS_374 geo restriction** — not applicable. This is a global consumer app; you don't want to block regions.
- **CKV_AWS_174 TLS 1.2** — the default certificate already negotiates TLS 1.2+, and `minimum_protocol_version` can't be set on the default cert anyway. Not applicable until you bring a custom cert.
- **CKV_AWS_68 WAF** — not applicable at this scale; the cost outweighs the benefit for a small launch.
- **CKV2_AWS_42 custom SSL** — needs an ACM cert and a domain you don't have yet. Not applicable now.
- **CKV2_AWS_32 response headers policy** — nice-to-have security headers, but a new resource. Defer.
- **CKV2_AWS_47 WAFv2 AMR** — not applicable; there is no WAF.

## Lambda (`lambda.tf`, each function)
- **CKV_AWS_158 log group KMS** — logs carry no sensitive data, and a CMK adds key management and cost. Not applicable.
- **CKV_AWS_338 one-year retention** — 14 days is reasonable for a small app; extend only if a compliance rule demands it. Optional.
- **CKV_AWS_272 code signing** — not applicable; you control the deploy pipeline that builds these zips.
- **CKV_AWS_116 DLQ** — these are synchronous API invocations, so API Gateway surfaces failures directly; a DLQ buys little here. Low priority.
- **CKV_AWS_173 env var encryption** — the environment holds only bucket name, table name, and CDN domain — no secrets. Not applicable.
- **CKV_AWS_115 concurrency limit** — optional cost ceiling; set `reserved_concurrent_executions` if you want a hard cap.
- **CKV_AWS_117 VPC** — not applicable. Lambda reaches S3 and DynamoDB over public AWS endpoints; a VPC would add NAT cost and cold-start latency for no gain.
- **CKV_AWS_50 X-Ray** — helpful for tracing but optional; `tracing_config { mode = "Active" }` if you want it.

## DynamoDB (`storage.tf:32`)
- **CKV_AWS_28 PITR** — matters; covered by the REVISE above.
- **CKV_AWS_119 customer-managed CMK** — the AWS-owned key is adequate for this data. Not applicable.

## S3 (`storage.tf:1`)
- **CKV2_AWS_62 event notifications** — not applicable; there is no processing pipeline reacting to uploads.
- **CKV_AWS_21 versioning** — mildly useful to guard against overwrite/delete, but it needs a separate `aws_s3_bucket_versioning` resource. Consider later.
- **CKV_AWS_144 cross-region replication** — not applicable; single region, small scale.
- **CKV_AWS_18 access logging** — needs a log bucket. Defer.
- **CKV2_AWS_61 lifecycle** — worth adding eventually to expire abandoned uploads, but a new resource. Defer.
- **CKV_AWS_145 KMS default encryption** — SSE-S3 AES256 is adequate for photos. Not applicable.