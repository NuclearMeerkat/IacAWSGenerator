aws_dynamodb_table.photos
- Enable point in time recovery (backup): Matters for data durability, recommended.
- Use customer-managed KMS key for encryption: Matters for stronger encryption control, recommended.

aws_lambda_function.photo_upload, photo_browse, photo_like (each)
- Lambda runtime deprecated: python3.9 is currently supported, no issue.
- Configure code-signing validation: Does not matter for this design, optional security enhancement.
- Configure Dead Letter Queue (DLQ): Could improve error handling, optional.
- Set function-level concurrent execution limit: Optional for cost/control, not critical.
- Configure Lambda inside a VPC: Not required for this design, optional.
- Enable X-Ray tracing: Useful for debugging, optional.

aws_api_gateway_rest_api.photo_api and related resources
- Ensure Create before destroy for API Gateway: Recommended for zero downtime deployments.
- Ensure Create before destroy for API deployments: Recommended for zero downtime deployments.
- Ensure API Gateway request validation: Missing, recommended to add to validate client input.

aws_s3_bucket.photo_storage
- Enable event notifications: Not required for this design, no events needed.
- Add lifecycle configuration: Recommended to manage storage costs, consider adding.
- Enable access logging: Recommended for audit and security, consider adding.
- Enable cross-region replication: Not required for this usage size, optional.
- Enable versioning: Recommended to protect against accidental deletes/overwrites.
- Use KMS encryption instead of AES256: Recommended for stronger encryption control.

Summary:
- DynamoDB: enable point-in-time recovery and switch to CMK encryption.
- S3 bucket: enable versioning, access logging, lifecycle; consider switching encryption to KMS CMK.
- API Gateway: add request validation; ensure create-before-destroy lifecycle.
- Lambdas: no runtime upgrade needed; DLQ, concurrency limits, VPC, code-signing, X-Ray are optional.
- S3 event notifications not needed.

REVISE: aws_dynamodb_table.photos point_in_time_recovery.enabled = true