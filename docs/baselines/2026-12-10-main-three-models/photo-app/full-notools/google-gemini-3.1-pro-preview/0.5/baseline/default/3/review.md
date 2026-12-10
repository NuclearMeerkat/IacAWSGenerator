This serverless architecture has zero standing charges; you are not billed if the resources sit idle. The S3 bucket, DynamoDB table (configured for on-demand capacity), Lambda functions, API Gateway, and Cognito User Pool all cost only with use. At the requested "small" load, your monthly bill will likely fall entirely within the AWS Free Tier. If usage grows beyond those free limits, the factor that will move your estimated bill the most is S3 data transfer out and storage, as serving photo files to users consumes significantly more bandwidth and space than the API requests or database metadata.

REVISE: aws_dynamodb_table.app_data point_in_time_recovery

**aws_dynamodb_table.app_data**
- CKV_AWS_28: Asks for point-in-time recovery; matters for recovering accidentally deleted app data.
- CKV_AWS_119: Asks for a customer-managed KMS key; does not apply as the default AWS-owned key is sufficient for this data.

**aws_lambda_function (upload, browse, like)**
- CKV_AWS_363: Asks to use a non-deprecated runtime; matters, consider updating from python3.9 to a newer release.
- CKV_AWS_272: Asks for code signing; does not apply as it is overkill for a small app.
- CKV_AWS_116: Asks for a Dead Letter Queue; does not apply because API Gateway invokes these synchronously.
- CKV_AWS_173: Asks to encrypt environment variables with KMS; does not apply as the variables only hold resource names, not secrets.
- CKV_AWS_115: Asks for a concurrency limit; does not apply for a small usage profile.
- CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply because S3 and DynamoDB are accessible over the public AWS network.
- CKV_AWS_50: Asks for X-Ray tracing; matters for debugging API performance.

**aws_api_gateway_rest_api.api**
- CKV_AWS_237: Asks for `create_before_destroy` lifecycle; matters to prevent downtime during API updates.

**aws_api_gateway_deployment.api_deployment**
- CKV_AWS_217: Asks for `create_before_destroy` lifecycle; matters to ensure smooth deployments.

**aws_api_gateway_method (upload_post, browse_get, like_post)**
- CKV2_AWS_53: Asks for request validation; matters for API robustness, though it requires defining request models.

**aws_s3_bucket.photos**
- CKV2_AWS_62: Asks for event notifications; does not apply as the design does not require event-driven processing.
- CKV2_AWS_61: Asks for a lifecycle configuration; does not apply unless you want to expire old photos.
- CKV_AWS_144: Asks for cross-region replication; does not apply for a small, single-region app.
- CKV_AWS_18: Asks for access logging; matters for auditing, but requires a separate logging bucket.
- CKV_AWS_21: Asks for versioning; matters to prevent accidental photo deletion, but requires a separate `aws_s3_bucket_versioning` resource in modern provider versions.
- CKV_AWS_145: Asks for KMS encryption; does not apply as Amazon S3 now applies AES-256 encryption by default.