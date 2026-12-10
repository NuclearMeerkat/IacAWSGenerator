## 29b97fd0-ff63-4483-b536-0d2f53ecf7f8

- Region defaults to us-east-1.
- Load defaults to small (about 1M requests and 50 GB a month); the request states no traffic figure.
- Photos are uploaded directly to S3 using presigned URLs issued by an API Lambda, so image bytes never pass through API Gateway or Lambda.
- Photo metadata and likes live in a single DynamoDB table with on-demand capacity, keyed so that a like is one item per (photoId, userId).
- Authentication is Amazon Cognito user pools; API Gateway uses a JWT authorizer so likes and uploads are tied to a real user.
- Photos are served read-only through CloudFront with an origin access control in front of the S3 bucket; the bucket blocks all public access.
- No VPC, NAT gateway, KMS key, or code signing is included because the request does not ask for them.
- Handler code for the Lambda functions is included so the configuration deploys, but application logic is not checked.
- Not built, because it is not AWS infrastructure: The mobile app itself (iOS/Android client, UI, camera and upload screens) is not this tool's job; only the AWS backend it talks to is built here.

