## c8b18e5e-2138-4613-8c2a-ebfb27ccffae

- Decided without a person: region is us-east-1 for general availability and cost efficiency.
- The usage is small, assuming typical launch traffic with about 1 million requests and 50 GB data per month.
- Photos will be stored in an S3 bucket with public read for browsing and private write access for uploads.
- A DynamoDB table will hold metadata about photos, likes, and user interactions for scalability and performance.
- A Lambda function behind an API Gateway will handle application logic like uploads, browsing, and likes, enabling a serverless backend.
- Cognito user pool will provide user authentication and authorization for the app.
- No VPC, NAT gateway, or KMS keys are included as none were requested.
- The lambda deployment package file "lambda_deployment_package.zip" must be provided externally and is not part of this infrastructure tool.
- Using aws_s3_bucket_acl, aws_s3_bucket_server_side_encryption_configuration, and aws_s3_bucket_versioning resource blocks instead of the deprecated inline arguments on aws_s3_bucket to manage ACL, encryption, and versioning respectively.
- The argument 'stage_name' is not supported in 'aws_api_gateway_deployment' resource in AWS provider version 5.0+, so it should be removed to pass validation.

