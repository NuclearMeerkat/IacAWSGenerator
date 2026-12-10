## b90cd388-9b91-4991-9c00-68cc5dccf51b

- Use us-east-1 as the AWS region for best latency and service availability.
- Use the 'small' usage tier as the expected load is not specified.
- Store uploaded photos in an S3 bucket with public read access for browsing.
- Use DynamoDB to store metadata about photos and likes for scalability and low latency.
- Use API Gateway and Lambda functions to handle upload, browsing, and liking operations.
- Use Cognito User Pools for user authentication and authorization to secure the API.
- The S3 bucket will use aws_s3_bucket_acl and aws_s3_bucket_website_configuration resources separately instead of deprecated acl and website arguments to comply with Terraform and AWS best practices.
- Public access block settings on the S3 bucket will be enabled to block public ACLs and policies, ignore public ACLs, and restrict public buckets to comply with security best practices, while still allowing public read access through bucket policy.
- The API Gateway deployment resource will not use the unsupported 'stage_name' argument but will create a separate aws_api_gateway_stage resource for the prod stage as recommended.
- Lambda integrations for browse GET method will use integration_http_method 'GET' instead of 'POST' to match the HTTP method.
- The Lambda function permissions' source_arn will be adjusted to match the correct API Gateway execution ARN pattern for each method.
- The 'stage_name' argument in aws_api_gateway_deployment is unsupported in the current AWS provider version, so a separate aws_api_gateway_stage resource will be used for the prod stage instead.
- S3 bucket public read access should be granted via bucket policy rather than using the 'public-read' ACL to comply with security best practices and avoid the CKV_AWS_20 warning.
- The 'stage_name' argument in aws_api_gateway_deployment is unsupported, so a separate aws_api_gateway_stage resource will be used for the prod stage instead to fix the validation error.
- S3 bucket public read access is granted only via bucket policy, not via ACL, to comply with security best practices and avoid CKV_AWS_70 check failure.

