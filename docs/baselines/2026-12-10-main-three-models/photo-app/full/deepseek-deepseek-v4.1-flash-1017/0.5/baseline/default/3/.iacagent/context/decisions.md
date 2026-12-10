## a36defa6-9678-4d26-ba82-e335dc16829f

- Mobile app client code is out of scope; only the AWS backend is built.
- Usage defaults to the small tier (~1M requests, ~50 GB/month) since no load figures were given.
- Authentication uses Amazon Cognito user pools with a mobile-friendly flow; users sign up and get a JWT for API calls.
- Photo binaries are stored in a private S3 bucket and served through CloudFront with signed URLs rather than public objects.
- Photo metadata, ownership, and likes are stored in DynamoDB tables (photos, likes) with on-demand capacity.
- The API is API Gateway (HTTP API) fronted by Lambda functions for upload, list, like, and unlike.
- A single region is used for everything; no multi-region replication.
- Application handler logic is written minimally and is not validated by this tool.
- Not built, because it is not AWS infrastructure: The mobile app itself (iOS/Android client) is not this tool's job; only the AWS backend infrastructure is built.

