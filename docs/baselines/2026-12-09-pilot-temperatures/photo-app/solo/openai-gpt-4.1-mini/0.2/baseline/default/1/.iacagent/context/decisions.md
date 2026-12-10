## 731bbb28-e2db-427b-a1c7-187a17111360

- Use AWS provider version >= 5.0.0
- Project tag set to 'mobile-photo-app'
- Create an S3 bucket for photo uploads, private with public access block all true
- Create a DynamoDB table for storing photo metadata and likes
- Create an IAM role and policy for Lambda with least privilege to access S3 and DynamoDB
- Create a Lambda function to handle photo metadata and likes
- Create an API Gateway HTTP API to expose Lambda endpoints

