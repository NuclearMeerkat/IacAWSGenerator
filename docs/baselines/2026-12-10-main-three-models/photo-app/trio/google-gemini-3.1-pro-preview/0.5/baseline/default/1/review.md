REVISE: aws_lambda_function.upload, aws_lambda_function.browse, aws_lambda_function.like: runtime

**aws_dynamodb_table.photos**
- Point in time recovery: Matters to protect user data and likes from accidental deletion.
- KMS CMK encryption: Does not apply, the AWS-owned default key is sufficient for non-sensitive metadata.

**aws_lambda_function (upload, browse, like)**
- Deprecated runtime: Matters, Python 3.9 is reaching end of support and should be updated.
- Code-signing: Does not apply for this simple app deployment.
- DLQ: Does not apply, these functions are invoked synchronously by API Gateway.
- Env var encryption: Does not apply, the bucket and table names are not sensitive.
- Concurrency limit: Does not apply for a small usage app.
- VPC: Does not apply, S3 and DynamoDB are reachable over the AWS network without a VPC.
- X-Ray tracing: Does not apply for a small usage app.

**aws_apigatewayv2_stage.default**
- Access logging: Matters for debugging API errors, but requires creating a new CloudWatch log group resource.

**aws_apigatewayv2_route (upload, browse, like)**
- Authorization type: Matters to protect the API using the Cognito User Pool, but requires a new authorizer resource.

**aws_s3_bucket.photos**
- Event notifications: Does not apply, uploads are handled by the API and Lambda, not direct-to-S3 uploads.
- Lifecycle configuration: Does not apply unless the app needs to automatically delete old photos.
- Access logging: Does not apply for a small usage app.
- Versioning: Does not apply, version history is unnecessary for simple photo uploads.
- Cross-region replication: Does not apply for a small, single-region app.
- KMS encryption: Does not apply, default Amazon S3 managed encryption is fine for public-facing photos.