## 16e806b8-cd6c-40a1-80c6-41e9f1e6558e

- Use AWS provider version >= 5.0.0
- Project tag set to 'mobile-photo-app'
- Use S3 for photo storage with private bucket and public access block
- Use DynamoDB table for photo metadata and likes with primary key 'PhotoID'
- Use Lambda function to handle photo uploads and likes
- Use API Gateway HTTP API for frontend to interact with Lambda
- Least privilege IAM roles for Lambda
- No public RDS or other DB, only DynamoDB

