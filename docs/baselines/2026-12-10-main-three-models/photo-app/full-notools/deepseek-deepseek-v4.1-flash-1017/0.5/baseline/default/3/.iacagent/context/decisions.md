## 18e62798-a394-4f0d-96ec-fcd9ce2be34e

- Mobile clients authenticate with Amazon Cognito (email sign-up, SRP flow) and send the resulting JWT to the API.
- Photos are uploaded directly to a private S3 bucket using short-lived presigned PUT URLs issued by a Lambda, so image bytes never pass through API Gateway or Lambda.
- Photo metadata and likes live in DynamoDB: one table for photo records keyed by photoId, and one table for likes keyed by photoId + userId so a user can like a photo only once.
- Browsing is served by API Gateway HTTP API + Lambda returning JSON metadata with CloudFront signed URLs; CloudFront sits in front of the S3 bucket using Origin Access Control, so the bucket stays private.
- Load is assumed to be a new app launch at the 'small' tier (about 1M requests and 50 GB a month); usage is recorded as an assumption because the request does not state it.
- Region defaults to us-east-1. No VPC, KMS key, NAT gateway, or code signing is included because the request does not ask for them.
- Lambda handler source is included as small Python files so the archive has something to package; application logic is not checked by this tool.

