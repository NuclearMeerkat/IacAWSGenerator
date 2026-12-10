**DynamoDB Table (`aws_dynamodb_table.metadata`)**
- CKV_AWS_28: Asks for point-in-time recovery; matters for protecting user data from accidental deletion.
REVISE: aws_dynamodb_table.metadata point_in_time_recovery
- CKV_AWS_119: Asks for KMS CMK encryption; does not apply as AWS-managed keys are sufficient for basic app metadata.

**Lambda Functions (`aws_lambda_function.upload`, `browse`, `like`)**
- CKV_AWS_363: Asks for a non-deprecated runtime; matters as Python 3.9 is nearing end of life.
REVISE: aws_lambda_function.upload runtime
REVISE: aws_lambda_function.browse runtime
REVISE: aws_lambda_function.like runtime
- CKV_AWS_272: Asks for code-signing; overkill for a small usage app.
- CKV_AWS_116: Asks for a DLQ; does not apply because these functions are invoked synchronously by API Gateway.
- CKV_AWS_173: Asks for KMS encryption of environment variables; does not apply as the table and bucket names are not sensitive.
- CKV_AWS_115: Asks for a concurrent execution limit; not necessary for a small usage app.
- CKV_AWS_117: Asks to place the Lambda in a VPC; does not apply as S3 and DynamoDB are securely accessed over the standard AWS network.
- CKV_AWS_50: Asks for X-Ray tracing; helpful for debugging but not strictly required for this simple design.

**API Gateway Methods (`aws_api_gateway_method.upload`, `browse`, `like`)**
- CKV_AWS_59: Asks to prevent open access; matters because a Cognito User Pool is provisioned but not attached to the endpoints.
REVISE: aws_api_gateway_method.upload authorization
REVISE: aws_api_gateway_method.browse authorization
REVISE: aws_api_gateway_method.like authorization
- CKV2_AWS_53: Asks for request validation; good practice but not strictly required for this basic setup.

**API Gateway Stage and Deployment (`aws_api_gateway_stage.prod`, `aws_api_gateway_deployment.api`, `aws_api_gateway_rest_api.api`)**
- CKV_AWS_237 / CKV_AWS_217: Asks for create-before-destroy lifecycle; matters for ensuring zero-downtime deployments when updating the API.
- CKV_AWS_76: Asks for access logging; matters for operational visibility and debugging.
- CKV_AWS_120: Asks for caching; does not apply as this is a dynamic API with small usage.
- CKV_AWS_73: Asks for X-Ray tracing; helpful but not strictly required.
- CKV2_AWS_4: Asks for logging level; matters for operational visibility.
- CKV2_AWS_51: Asks for client certificate authentication; does not apply as this is a mobile app backend.
- CKV2_AWS_29: Asks for WAF protection; overkill for a small usage app.

**S3 Bucket (`aws_s3_bucket.photos`)**
- CKV2_AWS_62: Asks for event notifications; does not apply as there is no async processing requirement.
- CKV2_AWS_61: Asks for a lifecycle configuration; not strictly required for a basic setup.
- CKV_AWS_18: Asks for access logging; overkill for a small usage app.
- CKV_AWS_144: Asks for cross-region replication; overkill for a small usage app.
- CKV_AWS_21: Asks for versioning; helpful for accidental deletes, but requires a separate resource in AWS provider v5.
- CKV_AWS_145: Asks for KMS encryption; does not apply as the default AWS-managed SSE-S3 encryption is sufficient.