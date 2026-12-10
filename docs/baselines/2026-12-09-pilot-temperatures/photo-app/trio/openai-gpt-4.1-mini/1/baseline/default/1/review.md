aws_dynamodb_table.photos_metadata
- asks for: enable point in time recovery (backup) - matters for this design, as it protects metadata and likes data
- asks for: use customer managed KMS key for encryption - does not matter here, AWS-managed encryption is enough for a low scale photo metadata table

aws_lambda_function.upload_photo, aws_lambda_function.list_photos, aws_lambda_function.like_photo (each Lambda)
- asks for: runtime not deprecated - python3.9 is currently supported, does not matter
- asks for: enable code-signing validation - does not matter for this simple public app
- asks for: configure a Dead Letter Queue (DLQ) - does not matter for this small public app and simple handlers
- asks for: encryption for Lambda environment variables - environment variables only contain table and bucket names, not secrets, so does not matter
- asks for: configure function-level concurrency limit - does not matter for small scale usage
- asks for: run Lambda inside a VPC - does not matter as it is a public app with no VPC dependencies
- asks for: enable X-Ray tracing - not required, optional monitoring enhancement

aws_api_gateway_rest_api.photo_app_api and its methods (get_photos, post_photo, post_like)
- asks for: Create before destroy lifecycle for API Gateway - does not matter critically here since there is a single deployment, but could be improved
- asks for: no open access to backend resources through API (authorization) - current authorization is NONE on all methods, this matters as it exposes methods without auth in a user authentication backend; should require Cognito user pool authorizer to secure API endpoints
- asks for: enable request validation on methods - matters to stop bad/invalid requests early, safer API
- asks for: create before destroy for API deployment - minor improvement, not critical

aws_s3_bucket.photo_storage
- asks for: enable event notifications on bucket - does not matter unless add processing workflows triggered by S3 events
- asks for: enable cross-region replication - does not matter at small scale, non-critical backup
- asks for: enable lifecycle configuration - useful to manage storage costs long term (e.g. expire old photos), but not mandatory now
- asks for: enable access logging on bucket - useful for audit, recommended but not mandatory
- asks for: enable versioning on bucket - useful for protecting against accidental deletes or overwrites, recommended for photo content but not mandatory
- asks for: encrypt bucket with KMS by default - bucket has default encryption not shown in config, but no kms_key_id attribute used; recommended but keeping AWS managed encryption acceptable

Summary:
The most significant findings that matter are:
- DynamoDB: enable point in time recovery
- API Gateway: no authorization currently -> should add Cognito authorizer to protect endpoints
- API Gateway: enable request validation on methods

Other findings like DLQ on Lambda, running in VPC, environment variable encryption do not matter for this design at small usage level and simple architecture.

No single attribute fix covers major issues, but the DynamoDB PITR can be fixed with one attribute change.

REVISE: aws_dynamodb_table.photos_metadata point_in_time_recovery enabled = true