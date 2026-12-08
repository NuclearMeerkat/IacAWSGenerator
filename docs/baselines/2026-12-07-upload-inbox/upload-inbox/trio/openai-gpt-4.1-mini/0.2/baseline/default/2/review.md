1. **DynamoDB Point in Time Recovery (main.tf:24, CKV_AWS_28)**  
   Finding: Point in time recovery (PITR) is not enabled for the DynamoDB table, which means you cannot restore the table to any second in the past 35 days.  
   Improvement: Enable PITR on the DynamoDB table to protect against accidental writes or deletes by allowing continuous backups.

2. **DynamoDB Encryption with Customer Managed CMK (main.tf:24, CKV_AWS_119)**  
   Finding: The DynamoDB table is not encrypted using a customer-managed AWS KMS key, which limits control over encryption keys.  
   Improvement: Use a customer-managed KMS key for encrypting the DynamoDB table to enhance security and key management control.

3. **SQS Queue Encryption (main.tf:40, CKV_AWS_27)**  
   Finding: The SQS queue does not have encryption enabled, risking data exposure at rest.  
   Improvement: Enable server-side encryption (SSE) on the SQS queue using AWS-managed or customer-managed KMS keys.

4. **Lambda Runtime Not Deprecated (main.tf:93 & 163, CKV_AWS_363)**  
   Finding: The Lambda functions use runtimes that may be deprecated, which could lead to security and maintenance issues.  
   Improvement: Update Lambda runtimes to the latest supported versions to ensure ongoing support and security patches.

5. **Lambda Code-Signing Validation (main.tf:93 & 163, CKV_AWS_272)**  
   Finding: Lambda functions are not configured to validate code-signing, which helps ensure only trusted code is deployed.  
   Improvement: Enable code-signing validation on Lambda functions to improve deployment security.

6. **Lambda Dead Letter Queue (DLQ) Configuration (main.tf:93 & 163, CKV_AWS_116)**  
   Finding: Lambda functions lack a Dead Letter Queue, which is useful for capturing failed events for troubleshooting.  
   Improvement: Configure a DLQ (SQS or SNS) for Lambda functions to handle failed invocations gracefully.

7. **Lambda Function-Level Concurrent Execution Limit (main.tf:93 & 163, CKV_AWS_115)**  
   Finding: No concurrency limits are set on Lambda functions, which could lead to resource exhaustion.  
   Improvement: Set a function-level concurrency limit to control resource usage and prevent throttling.

8. **Lambda Inside VPC (main.tf:93 & 163, CKV_AWS_117)**  
   Finding: Lambda functions are not configured inside a VPC, potentially exposing them to the public internet.  
   Improvement: Deploy Lambda functions inside a VPC for better network isolation and security.

9. **Lambda X-Ray Tracing Enabled (main.tf:93 & 163, CKV_AWS_50)**  
   Finding: X-Ray tracing is not enabled for Lambda functions, limiting observability and debugging capabilities.  
   Improvement: Enable AWS X-Ray tracing on Lambda functions to improve monitoring and troubleshooting.

10. **API Gateway Create Before Destroy (main.tf:186, CKV_AWS_237)**  
    Finding: API Gateway resources are not configured with create-before-destroy, risking downtime during updates.  
    Improvement: Enable create-before-destroy lifecycle policy to ensure zero downtime during API Gateway updates.

11. **API Gateway Open Access to Backend (main.tf:208, 226, 244, CKV_AWS_59)**  
    Finding: API Gateway allows open access to backend resources, increasing exposure risk.  
    Improvement: Restrict API Gateway access using authorization mechanisms like IAM, Cognito, or resource policies.

12. **CloudWatch Log Group Encryption (main.tf:280 & 290, CKV_AWS_158)**  
    Finding: CloudWatch Log Groups are not encrypted with KMS, risking log data exposure.  
    Improvement: Enable KMS encryption on CloudWatch Log Groups to secure log data at rest.

13. **CloudWatch Log Group Retention (main.tf:280 & 290, CKV_AWS_338)**  
    Finding: CloudWatch Log Groups do not retain logs for at least one year, which may impact compliance and auditing.  
    Improvement: Set log retention policies to keep logs for at least 365 days.

14. **API Gateway Request Validation (main.tf:208, 226, 244, CKV2_AWS_53)**  
    Finding: API Gateway requests are not validated, increasing risk of malformed or malicious inputs.  
    Improvement: Enable request validation on API Gateway methods to enforce schema and parameter checks.

15. **S3 Bucket Event Notifications (main.tf:15, CKV2_AWS_62)**  
    Finding: S3 buckets do not have event notifications enabled, limiting automation and monitoring capabilities.  
    Improvement: Configure event notifications for S3 buckets to trigger workflows or alerts on object changes.

16. **S3 Bucket Public Access Block (main.tf:15, CKV2_AWS_6)**  
    Finding: Public access block is not enabled on S3 buckets, risking unintended public exposure.  
    Improvement: Enable S3 Public Access Block settings to prevent public access to buckets and objects.

17. **S3 Bucket Lifecycle Configuration (main.tf:15, CKV2_AWS_61)**  
    Finding: S3 buckets lack lifecycle policies, which can lead to inefficient storage and higher costs.  
    Improvement: Define lifecycle rules to transition or expire objects automatically.

18. **S3 Bucket Access Logging (main.tf:15, CKV_AWS_18)**  
    Finding: Access logging is not enabled on S3 buckets, reducing visibility into bucket access patterns.  
    Improvement: Enable S3 access logging to track requests for security and auditing.

19. **S3 Cross-Region Replication (main.tf:15, CKV_AWS_144)**  
    Finding: Cross-region replication is not enabled, limiting disaster recovery capabilities.  
    Improvement: Enable cross-region replication to improve data durability and availability.

20. **S3 Bucket Versioning (main.tf:15, CKV_AWS_21)**  
    Finding: Versioning is not enabled on S3 buckets, risking data loss from accidental deletes or overwrites.  
    Improvement: Enable versioning to preserve, retrieve, and restore every version of every object.

21. **S3 Bucket Encryption with KMS (main.tf:15, CKV_AWS_145)**  
    Finding: S3 buckets are not encrypted by default with KMS, risking data exposure at rest.  
    Improvement: Enable default encryption using AWS KMS keys for S3 buckets to secure stored data.