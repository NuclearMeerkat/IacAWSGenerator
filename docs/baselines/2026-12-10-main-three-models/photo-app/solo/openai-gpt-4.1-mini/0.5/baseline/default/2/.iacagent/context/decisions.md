## 800924f9-9b3f-4b4b-9511-dc9e2aa94c0d

- The backend requires user photo storage, browsing, and liking functionality.
- Use AWS S3 for photo storage with private bucket and public access block.
- Use AWS DynamoDB for storing photo metadata and likes.
- Use AWS Lambda for backend logic with Python handlers.
- Use API Gateway HTTP API as the frontend for mobile app to interact with backend.
- Least privilege IAM roles for Lambda to access S3 and DynamoDB.
- No public RDS or other databases as not requested.
- No VPC or networking resources as not requested.

