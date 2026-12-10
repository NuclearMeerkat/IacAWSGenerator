In this configuration, there are no resources that incur a standing charge whether or not they are used, as the entire architecture is serverless. The S3 bucket, DynamoDB table (configured for on-demand pricing), Cognito User Pool, API Gateway, and Lambda functions cost only with use. Given the "small" usage requirement, your estimated monthly bill will likely be near zero because these services fit well within the AWS Free Tier. If usage scales up, the factor that would move your bill the most is the S3 storage and data transfer out (bandwidth), as photo-sharing applications inherently require storing and serving large media files to users.

REVISE: aws_dynamodb_table.metadata point_in_time_recovery

**aws_dynamodb_table.metadata**
- CKV_AWS_28: Asks for point-in-time recovery; matters for protecting metadata from accidental deletion or corruption.
- CKV_AWS_119: Asks for a customer-managed KMS key; does not apply, as AWS-owned default encryption is sufficient for a small app.

**aws_lambda_function.api_logic**
- CKV_AWS_363: Asks to avoid deprecated runtimes; Python 3.9 is still supported but upgrading to a newer version is good practice.
- CKV_AWS_272: Asks for code-signing; does not apply to a simple deployment pipeline.
- CKV_AWS_116: Asks for a Dead Letter Queue; does not apply because API Gateway invokes the Lambda synchronously.
- CKV_AWS_115: Asks for a concurrency limit; does not apply unless you need to strictly control costs or downstream throttling.
- CKV_AWS_117: Asks to deploy inside a VPC; does not apply, as S3 and DynamoDB are public AWS APIs and a VPC would only add NAT costs and cold starts.
- CKV_AWS_50: Asks for X-Ray tracing; matters for observability and troubleshooting API latency.

**aws_api_gateway_rest_api.api**
- CKV_AWS_237: Asks for `create_before_destroy` lifecycle; matters to prevent downtime during API updates.

**aws_api_gateway_method.proxy**
- CKV_AWS_59: Asks to restrict open access; matters, as the app requires Cognito authentication, so this method should use a Cognito authorizer.
- CKV2_AWS_53: Asks for request validation; matters for rejecting malformed requests before they hit Lambda.

**aws_api_gateway_deployment.api**
- CKV_AWS_217: Asks for `create_before_destroy` lifecycle; matters for zero-downtime deployments.

**aws_api_gateway_stage.prod**
- CKV_AWS_76, CKV2_AWS_4: Ask for access logging and logging levels; matters for monitoring API usage and errors.
- CKV_AWS_120: Asks for API caching; does not apply to a dynamic backend API with small usage.
- CKV_AWS_73: Asks for X-Ray tracing; matters for end-to-end request tracing.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply to a standard mobile app.
- CKV2_AWS_29: Asks for WAF protection; does not apply to a small usage app unless specific threats are anticipated.

**aws_s3_bucket.photos**
- CKV2_AWS_62: Asks for event notifications; does not apply as the design does not specify asynchronous processing of uploads.
- CKV2_AWS_61: Asks for a lifecycle configuration; matters for cost control (e.g., expiring old or deleted photos).
- CKV_AWS_18: Asks for access logging; matters for auditing who accesses the photos.
- CKV_AWS_144: Asks for cross-region replication; does not apply to a small, single-region deployment.
- CKV_AWS_21: Asks for versioning; matters for recovering accidentally deleted photos.
- CKV_AWS_145: Asks for KMS encryption; does not apply as S3 now applies AES-256 server-side encryption by default.