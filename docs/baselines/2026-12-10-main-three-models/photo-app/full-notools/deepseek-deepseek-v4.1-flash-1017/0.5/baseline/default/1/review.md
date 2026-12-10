There is no fixed monthly standing charge in this configuration; the bill is usage-based. Charges that accrue as long as data exists are S3 storage (including noncurrent versions because versioning is enabled), DynamoDB on-demand table storage, and CloudWatch Logs storage for the 14-day retention. Charges that appear only with use are Lambda invocations/duration, API Gateway HTTP API requests, CloudFront requests and data transfer, S3 PUT/GET requests, DynamoDB reads/writes, and Cognito monthly active users beyond any free tier. At the stated small load, CloudFront data transfer for photo browsing will usually move the bill most, followed by S3 storage/versioning; API Gateway, Lambda, DynamoDB, and logs should be minor. No real prices were supplied by a cost tool, so any dollar figure would be an estimate.

REVISE: `aws_dynamodb_table.photos` — enable `point_in_time_recovery`.

Grouped by resource:

**API Gateway**
- `CKV_AWS_76` access logging: useful for debugging/abuse review, but not required for a small MVP; needs stage logging config, not just an attribute.

**CloudFront**
- `CKV_AWS_305` default root object: does not apply; this distribution serves keyed photo objects, not a root document.
- `CKV_AWS_86` access logging: useful but not required for launch; standard logs add a log bucket and cost.
- `CKV_AWS_310` origin failover: does not matter here; there is one S3 origin.
- `CKV_AWS_374` geo restriction: not needed unless you have a regional compliance requirement.
- `CKV_AWS_174` TLS v1.2+: matters; set `viewer_certificate.minimum_protocol_version = "TLSv1.2_2021"`.
- `CKV_AWS_68` WAF: not needed for a small read-only CDN launch; revisit if abuse appears.
- `CKV2_AWS_42` custom SSL certificate: not needed; the default CloudFront domain is fine for launch.
- `CKV2_AWS_32` response headers policy: nice-to-have security headers, not required for this design.
- `CKV2_AWS_47` WAFv2 AMR/Log4j: not applicable; no WAF or Log4j surface here.

**DynamoDB**
- `CKV_AWS_28` PITR: matters; enable point-in-time recovery for photo metadata and likes.
- `CKV_AWS_119` KMS customer-managed key: not needed; AWS-managed encryption is adequate for this metadata.

**Lambda — `request_upload`, `list_photos`, `like_photo`**
- `CKV_AWS_272` code signing: not needed for this MVP.
- `CKV_AWS_116` DLQ: not needed for synchronous API-invoked Lambdas; would add an SQS resource.
- `CKV_AWS_173` env var encryption: not needed; env vars hold bucket/table names and the CloudFront domain, not secrets.
- `CKV_AWS_115` reserved concurrency: not needed at small usage; can cause avoidable throttling if set wrong.
- `CKV_AWS_117` VPC: not needed; these functions use only public AWS APIs.
- `CKV_AWS_50` X-Ray: useful later for tracing, but not required for launch.

**CloudWatch Logs**
- `CKV_AWS_158` KMS encryption: not needed; CloudWatch default encryption is fine for these logs.
- `CKV_AWS_338` one-year retention: not needed for a small MVP; 14 days is reasonable.

**S3**
- `CKV2_AWS_62` event notifications: not needed; there is no event-driven processing.
- `CKV2_AWS_61` lifecycle configuration: worth adding later for old-version cleanup/cost, but not required for launch.
- `CKV_AWS_18` access logging: not needed for the MVP; use CloudTrail data events if audit access is needed.
- `CKV_AWS_144` cross-region replication: not needed for this design.
- `CKV_AWS_145` KMS default encryption: not needed; SSE-S3/AES256 is sufficient here.

I would not add new resource types just to silence these checks.