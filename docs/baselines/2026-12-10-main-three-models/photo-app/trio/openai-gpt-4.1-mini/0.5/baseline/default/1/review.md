aws_dynamodb_table.photos_metadata:
- CKV_AWS_28: Enable point in time recovery (backup) - matters for data durability and recovery.
- CKV_AWS_119: Use customer-managed KMS key for encryption - matters for encryption control and compliance.

aws_dynamodb_table.photo_likes:
- CKV_AWS_28: Enable point in time recovery (backup) - matters for data durability and recovery.
- CKV_AWS_119: Use customer-managed KMS key for encryption - matters for encryption control and compliance.

aws_lambda_function.photo_upload, aws_lambda_function.photo_get, aws_lambda_function.photo_like (all three same findings):
- CKV_AWS_363: Lambda runtime not deprecated - runtime python3.9 is current, so does not matter.
- CKV_AWS_272: Configure Lambda to validate code-signing - matters for code integrity but optional depending on security policy.
- CKV_AWS_116: Configure Dead Letter Queue (DLQ) - matters for error handling and retries.
- CKV_AWS_115: Configure function-level concurrent execution limit - matters for throttling and cost control.
- CKV_AWS_117: Configure Lambda inside a VPC - does not matter unless Lambda needs VPC resources; likely not needed here.
- CKV_AWS_50: Enable X-Ray tracing - matters for observability but optional.

aws_api_gateway_rest_api.photo_api and related resources:
- CKV_AWS_237: Ensure create before destroy for API Gateway resources - matters for zero downtime deployments.
- CKV_AWS_217: Ensure create before destroy for API Gateway deployments - matters for zero downtime deployments.
- CKV2_AWS_53: Ensure API Gateway request validation is enabled - matters for input validation and security.

aws_s3_bucket.photos_bucket:
- CKV2_AWS_62: Enable event notifications - does not matter unless event-driven workflows are used.
- CKV_AWS_21: Enable versioning - matters for data protection and recovery.
- CKV_AWS_145: Encrypt bucket with KMS by default - matters for encryption control and compliance.
- CKV2_AWS_61: Enable lifecycle configuration - matters for cost optimization by managing object lifecycles.
- CKV_AWS_18: Enable access logging - matters for auditing access.
- CKV_AWS_144: Enable cross-region replication - does not matter for small usage or if DR is not required.

Summary:
- DynamoDB tables need point-in-time recovery enabled and customer-managed KMS keys for encryption.
- Lambda functions could benefit from DLQ, concurrency limits, and code-signing validation; runtime is current; VPC and X-Ray are optional.
- API Gateway needs request validation and create-before-destroy behavior.
- S3 bucket should enable versioning, default KMS encryption, lifecycle, and access logging; event notifications and cross-region replication are optional.

REVISE: aws_dynamodb_table.photos_metadata point_in_time_recovery.enabled
REVISE: aws_dynamodb_table.photo_likes point_in_time_recovery.enabled