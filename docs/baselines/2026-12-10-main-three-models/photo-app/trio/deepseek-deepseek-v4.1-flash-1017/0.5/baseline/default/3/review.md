REVISE: `aws_cloudfront_distribution.photos` — set `viewer_certificate.minimum_protocol_version = "TLSv1.2_2021"`.

Grouped by resource:

**API Gateway HTTP API stage**
- `CKV_AWS_76` access logging: asks for stage access logs. Useful for debugging/abuse, but enabling needs a log group plus stage `access_log_settings`; not a launch blocker for a small app.

**DynamoDB `photos` table**
- `CKV_AWS_28` PITR: enable `point_in_time_recovery`; metadata loss is plausible, so this matters.
- `CKV_AWS_119` CMK encryption: not needed; table encryption is already enabled, and a customer-managed key adds key-management overhead for no regulated-secret requirement.

**DynamoDB `likes` table**
- `CKV_AWS_28` PITR: same as above; lower stakes, but cheap and worth enabling.
- `CKV_AWS_119` CMK encryption: not needed; default encryption is sufficient here.

**CloudWatch log groups**
- `CKV_AWS_158` KMS encryption: not needed; logs are encrypted at rest by default and do not contain secrets.
- `CKV_AWS_338` 1-year retention: 14 days is reasonable for this app; change `retention_in_days` only if audit requirements demand it.

**Lambda functions — all four (`upload_url`, `list_photos`, `photo_detail`, `like`)**
- `CKV_AWS_272` code signing: not needed; there is no signed-artifact requirement.
- `CKV_AWS_116` DLQ: not applicable; these are synchronous API invocations, not async event processing.
- `CKV_AWS_173` env var encryption: not needed; env vars are bucket/table names and the CloudFront domain, not secrets.
- `CKV_AWS_115` reserved concurrency: optional; set `reserved_concurrent_executions` only if you need to cap blast radius.
- `CKV_AWS_117` VPC: not applicable; there are no VPC resources, and adding one would require NAT and extra cost.
- `CKV_AWS_50` X-Ray: optional observability; useful later, not required for launch.

**CloudFront distribution**
- `CKV_AWS_305` default root object: not applicable; this serves object keys, not a website root.
- `CKV_AWS_86` access logging: optional; needs a log bucket, not a launch blocker.
- `CKV_AWS_310` origin failover: not needed; single S3 origin.
- `CKV_AWS_374` geo restriction: not needed; global mobile audience, so `none` is intentional.
- `CKV_AWS_174` TLS v1.2+: matters; addressed by the `minimum_protocol_version` change above.
- `CKV_AWS_68` WAF: optional; consider if abuse appears, but not required for a small launch.
- `CKV2_AWS_42` custom SSL certificate: not needed; the default CloudFront certificate is fine for launch.
- `CKV2_AWS_32` response headers policy: optional; security headers matter more for HTML than image delivery.
- `CKV2_AWS_47` WAFv2 Log4j AMR: not applicable; no WAF and only static images.

**S3 photos bucket**
- `CKV2_AWS_62` event notifications: not applicable; the upload Lambda writes metadata directly, so there is no S3-triggered pipeline.
- `CKV2_AWS_61` lifecycle configuration: versioning will accumulate old versions; lifecycle is worth adding later, but it is a separate resource, not an attribute fix.
- `CKV_AWS_18` access logging: optional; not needed for a small app.
- `CKV_AWS_144` cross-region replication: not needed; single-region small deployment.
- `CKV_AWS_145` KMS default encryption: SSE-S3 is adequate; a customer-managed key is not needed for this design.