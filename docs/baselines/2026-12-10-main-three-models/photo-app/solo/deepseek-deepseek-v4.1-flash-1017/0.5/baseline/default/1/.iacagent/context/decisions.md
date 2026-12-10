## 0be9c07e-f85e-4ee5-a9a8-a5942c33b4ac

- Backend is a serverless REST API on API Gateway HTTP API backed by Lambda, DynamoDB, S3, and Cognito for user identity.
- Photos are uploaded directly to S3 via presigned URLs issued by the upload Lambda; the bucket stays private.
- Cognito user pool with email sign-in and a public (no secret) app client is used for mobile authentication; API routes are protected by a JWT authorizer.
- Two DynamoDB tables: photos (hash key photo_id) and likes (hash key photo_id, range key user_id), both on-demand.
- Lambda runtime is python3.12 and each function gets its own least-privilege role plus the AWS basic execution managed policy for logs.
- Region defaults to us-east-1 and the S3 bucket name is derived from the project name and account ID.

