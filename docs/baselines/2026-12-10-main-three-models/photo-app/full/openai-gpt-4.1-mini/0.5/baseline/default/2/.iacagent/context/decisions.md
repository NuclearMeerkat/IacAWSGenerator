## 09c2a6d1-4313-4d9d-99fa-8f2c5c9c3966

- Use us-east-1 as the AWS region as no region specified.
- The expected usage is small: about 1 million requests and 50 GB a month.
- User authentication is required for uploading and liking photos, so use Amazon Cognito for user management.
- Photos will be stored in an S3 bucket with public read access for browsing.
- Use AWS Lambda and API Gateway for backend API to handle uploads, browsing, and likes.
- Use DynamoDB to store metadata about photos, likes, and users.
- No VPC, KMS key, NAT gateway, or code signing required as not requested.
- Deployment packages for AWS Lambda functions are not provided and must be supplied externally for deployment.
- Deprecated S3 bucket arguments need to be replaced with the appropriate aws_s3_bucket_* resources as recommended by AWS provider documentation.
- The Lambda deployment packages (photo_upload.zip, photo_browse.zip, photo_like.zip) are not generated or provided by this tool and must be supplied externally before Terraform apply.

