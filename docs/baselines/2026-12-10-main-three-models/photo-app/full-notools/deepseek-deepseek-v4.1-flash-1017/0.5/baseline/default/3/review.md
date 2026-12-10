Terraform itself adds no AWS charge; this configuration has no fixed monthly standing charges—S3, DynamoDB `PAY_PER_REQUEST`, Lambda, API Gateway HTTP API, CloudFront, Cognito, and CloudWatch Logs bill on use, requests, storage, or MAUs, while IAM roles/policies, bucket-policy and log-group existence, and the default CloudFront certificate do not add fixed fees. At the stated small load, the bill will most likely be driven by CloudFront data transfer out and request charges for image delivery, then S3 storage and request costs; Lambda, HTTP API calls, DynamoDB on-demand reads/writes, Cognito MAU beyond any free tier, and CloudWatch log ingestion/storage should be minor. Any dollar figure is an estimate because no pricing tool or cost check was provided.

REVISE: `aws_dynamodb_table.photos` and `aws_dynamodb_table.likes` — add `point_in_time_recovery { enabled = true }`. Metadata and likes are the only durable state in the system; S3 holds the bytes but the app is unusable if the tables are lost, and PITR is cheap at this scale.

Everything else, grouped by resource:

**API Gateway (`api.tf:78`)**
- CKV_AWS_76 access logging — useful for debugging, but it needs a log group plus `access_log_settings`, not a single attribute. Reasonable later; not a launch blocker.

**DynamoDB (`dynamodb.tf:1`, `:12`)**
- CKV_AWS_28 PITR — matters, see REVISE above.
- CKV_AWS_119 KMS CMK — does not apply. Photo metadata and like rows aren't sensitive; default AWS-owned encryption is adequate and a CMK only adds key-management overhead.

**CloudWatch log groups (`lambda.tf:19`, `:24`, `:29`)**
- CKV_AWS_158 KMS encryption — does not apply. Logs hold request IDs and paths, no secrets.
- CKV_AWS_338 one-year retention — does not apply. 14 days is a deliberate cost choice for a small app.

**Lambda functions (`lambda.tf:34`, `:55`, `:76`)**
- CKV_AWS_272 code signing — does not apply at this scale.
- CKV_AWS_116 DLQ — does not apply. These are synchronous API Gateway invocations; DLQs are for async invokes.
- CKV_AWS_173 env-var KMS — does not apply. The variables are table names, bucket name, and the CloudFront domain; nothing secret.
- CKV_AWS_115 reserved concurrency — optional cost guard; not required.
- CKV_AWS_117 VPC — does not apply. The functions need outbound access to S3 and DynamoDB; putting them in a VPC would force a NAT gateway for no benefit.
- CKV_AWS_50 X-Ray — nice-to-have, not required.

**CloudFront (`storage.tf:55`)**
- CKV_AWS_305 default root object — does not apply. You serve individual image keys, not a website index.
- CKV_AWS_86 access logging — optional, not required.
- CKV_AWS_310 origin failover — does not apply. Single S3 origin; failover is overkill.
- CKV_AWS_374 geo restriction — does not apply. A global mobile audience is the point; `restriction_type = "none"` is intentional.
- CKV_AWS_174 TLS 1.2 minimum — cannot be set on the default CloudFront certificate; fixing it means an ACM cert (new resource). Leave for launch.
- CKV_AWS_68 WAF — does not apply at this scale; adds cost.
- CKV2_AWS_42 custom SSL cert — requires an ACM cert resource; not needed with the default domain.
- CKV2_AWS_32 response headers policy — optional hardening, not required.
- CKV2_AWS_47 WAFv2 AMR — does not apply; depends on a WAF that isn't present.

**S3 bucket (`storage.tf:1`)**
- CKV2_AWS_62 event notifications — does not apply. No processing pipeline consumes uploads.
- CKV_AWS_144 cross-region replication — does not apply. Single-region small app.
- CKV_AWS_18 access logging — optional.
- CKV2_AWS_61 lifecycle — worth adding later as photos accumulate, but it's a separate resource, not a launch blocker.
- CKV_AWS_21 versioning — could protect against accidental overwrite/delete, but adds storage cost; not required at launch.
- CKV_AWS_145 KMS encryption — does not apply. Photos are public-facing content; AES256 is fine.