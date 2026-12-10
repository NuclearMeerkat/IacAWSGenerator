## dcf3ae84-c3e4-4249-a6b3-04fbdb08a843

- Use us-east-1 as the AWS region as none was specified.
- The usage is small, suitable for about 1 million requests and 50 GB a month.
- The backend will include photo storage, user interaction tracking (likes), and browsing capability.
- Use Amazon S3 for photo storage.
- Use Amazon DynamoDB for metadata and likes storage for scalability and low latency.
- Use Amazon API Gateway and AWS Lambda to provide the backend API endpoints for uploading, browsing, and liking photos.
- Use AWS Cognito for user authentication and management, as user accounts are implied by liking photos.
- Terraform AWS provider version 5.x requires separate resources for S3 bucket ACL, versioning, encryption, and lifecycle configuration instead of inline arguments.
- API Gateway stage_name argument is no longer valid in aws_api_gateway_deployment resource and must be moved to aws_api_gateway_stage resource.
- Tags argument is not supported directly inside some resources and should be applied via provider default_tags or separate tagging resources.
- Terraform AWS provider version 5.x does not support the 'tags' argument directly inside aws_s3_bucket and aws_dynamodb_table resources; tags should be applied via provider default_tags or separate tagging resources or removed where unsupported.

