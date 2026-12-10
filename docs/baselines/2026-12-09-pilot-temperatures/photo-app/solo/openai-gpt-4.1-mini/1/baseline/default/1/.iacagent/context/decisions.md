## f525f04c-593c-4e65-9ca1-a5b3e59a6c76

- Use AWS provider version >= 5.0.0
- Project tag set to 'mobile-photo-app'
- Use S3 for photo storage, private bucket with public access block
- Use DynamoDB table to store photo metadata with likes count
- Use Lambda function to handle likes increment
- Minimal IAM roles with least privilege
- No VPC explicitly created, Lambda runs in default VPC
- No API Gateway requested so assume direct Lambda invocation or future integration

