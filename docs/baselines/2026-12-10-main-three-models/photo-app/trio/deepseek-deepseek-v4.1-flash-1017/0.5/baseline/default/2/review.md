REVISE: `aws_cloudfront_distribution.photos` — set `viewer_certificate.minimum_protocol_version = "TLSv1.2_2021"` (currently only the default cert is set, so the floor is TLSv1).

Grouped by resource, one line per finding:

**aws_cloudfront_distribution.photos (main.tf:70)**
- CKV_AWS_305 default root object — asks for an index object; doesn't apply, the app requests explicit `photos/{id}` keys, no directory browsing.
- CKV_AWS_86 access logging — asks to log viewer requests; useful for ops but needs a separate log bucket, skip at this scale.
- CKV_AWS_310 origin failover — asks for a secondary origin; doesn't apply, there's one S3 origin and failover adds nothing.
- CKV_AWS_374 geo restriction — asks to restrict by country; doesn't apply, audience is global.
- CKV_AWS_174 TLS 1.2+ — **matters**: set `minimum_protocol_version = "TLSv1.2_2021"` on the viewer certificate.
- CKV_AWS_68 WAF — asks for a WAF ACL; adds cost/complexity, not warranted for a small launch.
- CKV2_AWS_42 custom SSL certificate — asks for an ACM cert on a custom domain; doesn't apply until you own a domain.
- CKV2_AWS_32 response headers policy — security headers are nice-to-have; a new resource, not required now.
- CKV2_AWS_47 WAFv2 AMR/Log4j — doesn't apply, no WAF and no Java/Log4j in the stack.

**aws_dynamodb_table.photos (main.tf:149)**
- CKV_AWS_28 PITR — **matters**: enable `point_in_time_recovery` so metadata isn't lost to a bad write.
- CKV_AWS_119 CMK encryption — default AWS-managed encryption is adequate for photo metadata; a CMK isn't needed, doesn't apply.

**aws_dynamodb_table.likes (main.tf:171)**
- CKV_AWS_28 PITR — **matters**: same, enable `point_in_time_recovery`.
- CKV_AWS_119 CMK encryption — same as above, doesn't apply.

**CloudWatch log groups (main.tf:191, 196, 201)**
- CKV_AWS_158 KMS encryption — logs hold request IDs and stack traces, nothing sensitive; default encryption is fine, doesn't apply.
- CKV_AWS_338 1-year retention — 14 days is a reasonable cost choice for a small app; optional, not required.

**Lambda functions (main.tf:326, 344, 362)**
- CKV_AWS_272 code signing — first-party code only; doesn't apply.
- CKV_AWS_116 DLQ — these are synchronous API invocations, not async; a DLQ adds little here, skip.
- CKV_AWS_173 env var encryption — the env vars are table and bucket names, no secrets; doesn't apply.
- CKV_AWS_115 reserved concurrency — not needed at small scale; skip.
- CKV_AWS_117 VPC — no VPC resources and the functions only reach managed services; doesn't apply.
- CKV_AWS_50 X-Ray — optional; `tracing_config { mode = "Active" }` if you want request tracing, otherwise fine.

**aws_apigatewayv2_stage.default (main.tf:460)**
- CKV_AWS_76 access logging — helpful for debugging but needs a log group wired to the stage; optional at this scale.

**aws_s3_bucket.photos (main.tf:29)**
- CKV2_AWS_62 event notifications — no downstream processing; doesn't apply.
- CKV2_AWS_61 lifecycle — versioning is on, so a lifecycle rule to expire old versions would trim cost; optional.
- CKV_AWS_18 access logging — CloudFront already fronts reads; doesn't apply.
- CKV_AWS_144 cross-region replication — single-region small app; doesn't apply.
- CKV_AWS_145 KMS default encryption — SSE-S3 default is fine for photos; a CMK isn't needed, doesn't apply.

Net: the two changes worth making are the CloudFront TLS floor (attribute) and DynamoDB PITR on both tables. Everything else is either not applicable to this design or a cost/complexity tradeoff you can defer.