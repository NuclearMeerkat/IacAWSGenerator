## cf38d8f9-26f0-4f36-bb5f-88ff1714f7c1

- Load is unknown at launch, so the design targets the small tier (about 1M requests and 50 GB a month) and scales later.
- Clients upload directly to S3 using presigned URLs issued by a Lambda, so photo bytes never pass through the API.
- Cognito user pool holds accounts; API Gateway HTTP API validates the JWT authorizer so likes and uploads are tied to a user.
- DynamoDB stores photo metadata and likes in one on-demand table keyed by photo id, with a like item per user per photo.
- CloudFront serves the photo bucket so browsing does not hit S3 directly; the bucket stays private.
- S3 default encryption is used; no customer KMS key, VPC, or NAT gateway is added because the request does not call for them.
- Lambda handler source is included only to make the configuration deployable; application logic is not checked.

