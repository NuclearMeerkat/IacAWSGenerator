## 556e7916-c4b5-4b0c-9efd-cd67c5a4e178

- Launch-stage mobile app, so usage is priced at the small tier (about 1M requests and 50 GB a month); raise it later if traffic grows.
- Photos are uploaded by signed-in users and served back privately, so the bucket blocks all public access and CloudFront reaches it through an origin access control.
- Users are authenticated with Cognito user pools, since likes and uploads must be tied to an identity.
- Photo metadata and likes live in a single DynamoDB table with on-demand capacity, keyed so a photo's likes can be queried directly.
- Uploads go to S3 through presigned URLs issued by the API rather than streaming binaries through Lambda; the exact URL-signing handler is application code and is not checked here.
- No VPC, KMS key, NAT gateway, or code signing is included, because the request does not call for them.
- One region for everything.
- Not built, because it is not AWS infrastructure: The mobile app itself, and the Lambda handler source that issues presigned upload URLs and records likes, are not this tool's job; only the AWS infrastructure is written here.

