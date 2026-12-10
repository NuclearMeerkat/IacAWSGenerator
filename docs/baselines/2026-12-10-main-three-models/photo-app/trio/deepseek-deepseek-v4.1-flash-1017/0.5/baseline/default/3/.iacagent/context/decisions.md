## 1b42ad48-c51d-419a-80c2-ae35ad02391f

- Mobile app client code is not built here; only the AWS backend it calls.
- Default load tier 'small' (~1M requests, 50 GB/month) since the request states no expected traffic.
- Cognito user pools handle sign-up/sign-in so uploads and likes are tied to a user identity.
- Photos are stored in a single S3 bucket with private objects served through CloudFront using signed URLs; no public bucket access.
- DynamoDB on-demand tables hold photo metadata and likes, keyed by photo id and user id.
- API Gateway (HTTP API) fronts Lambda handlers for upload URL issuance, listing, and liking.
- Handler code is minimal and included only because the infrastructure references it; application logic is not checked.
- Single region, no VPC, no KMS customer key, no code signing, since none were requested.
- Not built, because it is not AWS infrastructure: The mobile app itself (iOS/Android client) is not this tool's job; the AWS backend it talks to is.

