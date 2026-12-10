REVISE: aws_lambda_function.upload runtime

**aws_dynamodb_table.metadata**
- CKV_AWS_28 (Point in time recovery): Asks to enable backups. Recommended to protect user metadata and likes from accidental deletion.
- CKV_AWS_119 (KMS CMK): Asks for a customer-managed key. The default AWS-owned key is sufficient since this table does not hold highly sensitive data.

**aws_lambda_function (upload, browse, like)**
- CKV_AWS_363 (Deprecated runtime): Asks to use a current runtime. Updating `runtime` to `python3.12` or newer resolves this.
- CKV_AWS_272 (Code-signing): Asks to validate code signatures. Unnecessary overhead for this simple architecture.
- CKV_AWS_116 (DLQ): Asks for a Dead Letter Queue. Does not apply; these functions are invoked synchronously by API Gateway, which handles errors directly.
- CKV_AWS_173 (Env var encryption): Asks to encrypt environment variables with KMS. Does not apply; the variables only contain non-sensitive bucket and table names.
- CKV_AWS_115 (Concurrency limit): Asks for a function-level concurrency limit. Not strictly required unless you need to throttle invocations.
- CKV_AWS_117 (VPC): Asks to place the Lambda in a VPC. Does not apply; the functions only access S3 and DynamoDB, which are public AWS services.
- CKV_AWS_50 (X-Ray tracing): Asks to enable tracing. Helpful for debugging but not required for basic functionality.

**aws_apigatewayv2_stage.default**
- CKV_AWS_76 (Access logging): Asks to enable API access logs. Recommended for monitoring API usage and debugging errors.

**aws_apigatewayv2_route (upload, browse, like)**
- CKV_AWS_309 (Authorization type): Asks to specify an authorization type. Important for `upload` and `like` routes to prevent abuse, though `browse` may intentionally be public.

**aws_s3_bucket.photos**
- CKV2_AWS_62 (Event notifications): Asks to enable event notifications. Does not apply; the design does not currently rely on S3 events.
- CKV2_AWS_61 (Lifecycle configuration): Asks for a lifecycle rule. Not required unless you plan to expire or transition older photos.
- CKV_AWS_18 (Access logging): Asks to log bucket access. Good practice for auditing, but not strictly required for a small app.
- CKV_AWS_144 (Cross-region replication): Asks to replicate data to another region. Overkill for a small usage app.
- CKV_AWS_21 (Versioning): Asks to enable bucket versioning. Recommended to protect photos from accidental overwrites or deletes.
- CKV_AWS_145 (KMS encryption): Asks for KMS encryption. The default Amazon S3 managed keys (SSE-S3) are sufficient for user-uploaded photos.