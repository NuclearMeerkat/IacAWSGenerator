## ad385e31-8fe0-4f55-a7f1-6fd155a4ca3a

- Use us-east-1 as the AWS region for the backend.
- The usage is small, suitable for a small public app with about 1 million requests and 50 GB data per month.
- The backend needs storage for photos, a database for metadata and likes, and an API to handle uploads, browsing, and liking.
- No special security policies or encryption requirements were mentioned, so default AWS managed keys will be used for storage and database.
- No need for VPC, KMS keys, NAT gateways, or code signing unless specified later.

