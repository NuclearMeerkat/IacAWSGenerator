## 8801d09a-8611-4c6b-9a4a-0e71c4ecf243

- Load is unstated; assuming `small` (about 1M requests and 50 GB a month) for a newly launched app.
- Region us-east-1, single region for everything.
- Photos upload directly to S3 using presigned PUT URLs issued by the API, so image bytes never pass through Lambda.
- Photo metadata and like counts live in DynamoDB; likes are stored as one item per (photoId, userId) so a like is idempotent.
- Photos are private in S3 and served through CloudFront with an origin access control; the app reads them via short-lived signed URLs.
- Authentication is a Cognito user pool with a mobile app client; the HTTP API validates the JWT authorizer.
- Lambda handler source is written small and inline; application logic is not checked by this tool.
- The mobile app itself is not built here.
- Not built, because it is not AWS infrastructure: The mobile app client itself (iOS/Android UI, camera and upload screens) is not this tool's job; only the AWS backend it talks to is built here.

