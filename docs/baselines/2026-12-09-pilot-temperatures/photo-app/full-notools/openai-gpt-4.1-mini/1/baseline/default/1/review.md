The monthly AWS cost includes always-on charges from the DynamoDB table (pay-per-request mode means you pay only for reads/writes consumed, so it's usage-based) and the API Gateway REST API (which bills by API calls; no fixed monthly fee). S3 bucket storage costs are usage-based—billed for GB stored and requests—while Lambda charges depend on the number of invocations, duration, and memory size. The biggest cost driver at your usage scale ("small") will likely be Lambda invocations and API Gateway calls, followed by S3 storage and DynamoDB request units consumed. IAM roles and policies have no cost. This setup avoids standing costs from resources like NAT Gateway or provisioned DynamoDB capacity. Some prices are estimates without a cost check tool.

aws_dynamodb_table.photos:
- Enable point-in-time recovery backup: matters for data durability and recovery.
- Use KMS Customer Managed CMK for encryption: generally good security but may be optional if data is not highly sensitive; current default AWS KMS encryption is acceptable for this design.

aws_lambda_function.upload_photo, aws_lambda_function.get_gallery, aws_lambda_function.like_photo:
- Lambda runtime deprecated: The used runtime "python3.9" is currently supported, so no action.
- Configure Lambda for code-signing validation: can improve security but not mandatory for this design.
- Configure Dead Letter Queue (DLQ): improves error handling and debugging; advisable but not strictly mandatory.
- Configure function-level concurrency limit: helps control costs and throttling, but not strictly mandatory.
- Configure Lambda inside a VPC: only if Lambda needs access to VPC resources; likely not required here.
- Enable X-Ray tracing: useful for observability but optional for this usage.

aws_api_gateway_rest_api.photo_api and children (methods, integrations, deployments):
- Ensure create before destroy lifecycle for API Gateway and deployments: improves smooth updates; advisable but not blocking.
- No open access to backend resources through API: currently authorization is "NONE" which allows open public access; this matters because APIs are open without authorization.
- Ensure API Gateway request validation: currently missing; it matters to validate inputs and avoid invalid requests.

aws_s3_bucket.photo_bucket:
- Enable event notifications: recommended if triggers needed, else not required here.
- Enable lifecycle configuration: recommended for cost management; advisable.
- Enable bucket access logging: helpful for security audits; advisable.
- Enable cross-region replication: usually for disaster recovery; optional and may not be required.
- Enable bucket versioning: useful for recovery from accidental deletes; advisable.
- Encrypt with KMS by default: bucket uses default encryption (not specified), advisable for better data protection but not mandatory if data is public images.

Summary:
- DynamoDB point-in-time recovery should be enabled.
- DynamoDB customer-managed KMS key encryption is optional here.
- Lambda functions do not need runtime update.
- Code-signing, DLQ, concurrency, VPC, X-Ray are optional.
- API Gateway should add authorization or usage plans to avoid open access.
- API Gateway request validation should be added.
- S3: enable versioning, lifecycle, access logging; encryption and replication optional.

No single attribute change fully solves open API access or request validation issues. The clearest needed fix is DynamoDB point-in-time recovery enabled.  
Recommend adding `point_in_time_recovery { enabled = true }` to aws_dynamodb_table.photos.

REVISE: aws_dynamodb_table.photos point_in_time_recovery