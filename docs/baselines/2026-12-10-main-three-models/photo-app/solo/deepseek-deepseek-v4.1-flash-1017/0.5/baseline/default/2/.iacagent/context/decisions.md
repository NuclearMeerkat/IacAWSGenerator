## 3a55d98c-adb9-4222-ad43-6389ac014dc1

- Single-region deployment in us-east-1; project name is 'photoapp'.
- Photos are stored in a private S3 bucket; clients receive short-lived presigned PUT URLs from the API instead of uploading through Lambda.
- Photo metadata lives in a DynamoDB table keyed by photoId; likes live in a separate table keyed by photoId + userId so a user can like a photo only once.
- API Gateway REST API (regional) exposes GET /photos, POST /photos, and POST /photos/{photoId}/like; no authorizer is added because the prompt did not ask for one, so endpoints are open and callers pass userId in the request body.
- Lambda runs on python3.12 with one least-privilege IAM role per function.
- No VPC, NAT, KMS key, or code-signing resources are created.

