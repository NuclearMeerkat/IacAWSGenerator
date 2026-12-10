## 533eaa54-015e-4b4d-9962-7a2c3036748a

- Decided on AWS region us-east-1 as a common default for broad availability.
- Usage set to small as typical for a new mobile app launch with moderate traffic.
- Photos will be stored in S3 for scalable object storage.
- A DynamoDB table will be used to store metadata about photos, likes, and users for low-latency access.
- An API Gateway will provide a RESTful API for the mobile app to upload photos, browse, and like photos.
- AWS Lambda functions will implement the backend logic triggered by API Gateway requests.
- Cognito User Pool will be used for user authentication and management.
- CloudFront distribution will be used to serve photos globally with low latency.
- No VPC, KMS key, NAT gateway, or code signing is required as per the prompt.
- Decided without a person: Lambda function code deployment method is not specified, so no filename, image_uri, or s3_bucket for code source was provided, causing validation errors. The safest fix is to assume local deployment with a filename pointing to a zip archive of the function code, which must be added to each aws_lambda_function resource.
- Decided without a person: The 'stage_name' argument in aws_api_gateway_deployment is unsupported in the provider version used; it should be replaced with 'stage_name' inside a 'stage' block or omitted to use the default stage. The safest fix is to remove 'stage_name' from aws_api_gateway_deployment and create a separate aws_api_gateway_stage resource for the 'prod' stage.

