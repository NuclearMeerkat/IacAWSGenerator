In this configuration, there are no resources that incur a standing charge whether or not they are used. All of the provisioned services—the S3 bucket, DynamoDB table (configured with on-demand pricing), API Gateway, Lambda functions, and Cognito User Pool—cost only with use. Because your expected usage is small, your monthly cost is an estimate that will likely stay within or very close to the AWS Free Tier limits. At this scale, what would move the bill the most is the S3 storage volume for the uploaded photos and the outbound data transfer costs generated when users browse and download those images.

REVISE: aws_api_gateway_method.upload authorization
REVISE: aws_api_gateway_method.browse authorization
REVISE: aws_api_gateway_method.like authorization

**aws_dynamodb_table.photos**
- CKV_AWS_28: Asks for point-in-time recovery. This matters to prevent accidental loss of photo metadata and likes.
- CKV_AWS_119: Asks for a customer-managed KMS key. Does not apply; AWS-managed encryption is sufficient for this non-sensitive data.

**aws_lambda_function (upload, browse, like)**
- CKV_AWS_363: Asks to use a non-deprecated runtime. This matters; Python 3.9 is aging out, so updating to a newer version like 3.12 is recommended.
- CKV_AWS_272: Asks for code signing. Does not apply for this small usage scenario.
- CKV_AWS_116: Asks for a Dead Letter Queue. Does not apply; API Gateway invokes these synchronously, so DLQs won't capture failures.
- CKV_AWS_173: Asks for environment variable encryption. Does not apply; the variables only contain bucket and table names, which are not secret.
- CKV_AWS_115: Asks for a concurrency limit. Does not apply for this small-scale app.
- CKV_AWS_117: Asks to place the Lambda in a VPC. Does not apply; S3 and DynamoDB are accessed via public AWS endpoints.
- CKV_AWS_50: Asks for X-Ray tracing. Helpful for debugging but not strictly required.

**aws_api_gateway_rest_api.api**
- CKV_AWS_237: Asks for create-before-destroy lifecycle. Helpful for zero-downtime updates but not strictly required for a small app.

**aws_api_gateway_method (browse, upload, like)**
- CKV_AWS_59: Asks to secure the API. This matters heavily; the requirements specify Cognito for authentication, but these methods have `authorization = "NONE"`.
- CKV2_AWS_53: Asks for request validation. Good practice but not strictly required.

**aws_s3_bucket.photos**
- CKV2_AWS_62: Asks for event notifications. Does not apply; the app doesn't use S3 events.
- CKV_AWS_18: Asks for access logging. Good for auditing but not strictly required for a small app.
- CKV_AWS_21: Asks for versioning. Matters to prevent accidental deletion or overwriting of user photos.
- CKV_AWS_145: Asks for customer-managed KMS encryption. Does not apply; default AWS-managed encryption is fine.
- CKV2_AWS_61: Asks for a lifecycle configuration. Does not apply unless you want to expire old photos.
- CKV_AWS_144: Asks for cross-region replication. Does not apply for this small, single-region app.