## 7c72807e-6d44-44f5-952e-1dbf172dc892

- Photos are stored in a private S3 bucket; clients upload and download via short-lived presigned URLs issued by Lambda.
- Photo metadata lives in a DynamoDB table keyed by photo_id with a created_at GSI for browsing newest-first; likes live in a separate table keyed by photo_id + user_id, and a like counter is maintained on the photo item.
- Three Python 3.12 Lambdas (upload, list, like) sit behind a single REST API Gateway stage named prod with Lambda proxy integrations.
- The prompt does not mention authentication or user management, so no Cognito user pool or authorizer is created and API methods use authorization = NONE; user_id is supplied by the client in the request body.
- No VPC, NAT gateway, KMS key, or custom domain is created because the prompt does not ask for them.
- The S3 bucket name is suffixed with the AWS account ID for global uniqueness; the region defaults to us-east-1 and the project prefix defaults to photo-app.

