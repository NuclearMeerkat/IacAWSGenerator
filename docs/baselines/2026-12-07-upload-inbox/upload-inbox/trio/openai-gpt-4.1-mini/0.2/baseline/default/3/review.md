1. **DynamoDB Point in Time Recovery (main.tf:23, CKV_AWS_28)**  
   Finding: Point in time recovery (PITR) is not enabled for the DynamoDB table, which means you cannot restore the table to any second in the preceding 35 days.  
   Improvement: Enable PITR on the DynamoDB table to protect against accidental writes or deletes by allowing continuous backups.

2. **DynamoDB Encryption with Customer Managed CMK (main.tf:23, CKV_AWS_119)**  
   Finding: The DynamoDB table is not encrypted using a customer-managed AWS KMS key, relying instead on default encryption.  
   Improvement: Use a customer-managed KMS key for encryption to have better control over key policies and lifecycle.

3. **SQS Queue Encryption (main.tf:34, CKV_AWS_27)**  
   Finding: Data stored in the SQS queue is not encrypted, potentially exposing sensitive messages.  
   Improvement: Enable server-side encryption (SSE) on the SQS queue using AWS KMS.

4. **CloudWatch Log Group Encryption (main.tf:77 & 157, CKV_AWS_158)**  
   Finding: CloudWatch Log Groups are not encrypted with KMS, risking exposure of log data.  
   Improvement: Enable KMS encryption on CloudWatch Log Groups to secure log data at rest.

5. **CloudWatch Log Group Retention (main.tf:77 & 157, CKV_AWS_338)**  
   Finding: CloudWatch Log Groups do not retain logs for at least one year, which may hinder long-term auditing and compliance.  
   Improvement: Set log retention to at least 365 days to meet compliance and forensic requirements.

6. **Lambda Runtime Not Deprecated (main.tf:82 & 162, CKV_AWS_363)**  
   Finding: Lambda functions are using deprecated runtimes, which may lack security patches and updates.  
   Improvement: Update Lambda functions to use supported and current runtimes.

7. **Lambda Code Signing Validation (main.tf:82 & 162, CKV_AWS_272)**  
   Finding: Lambda functions are not configured to validate code signing, increasing risk of unauthorized code deployment.  
   Improvement: Enable code-signing validation on Lambda functions to ensure only trusted code is deployed.

8. **Lambda Dead Letter Queue (DLQ) Configuration (main.tf:82 & 162, CKV_AWS_116)**  
   Finding: Lambda functions are not configured with a DLQ, risking loss of failed event data.  
   Improvement: Configure a DLQ (SQS or SNS) for Lambda functions to capture failed events for troubleshooting.

9. **Lambda Environment Variable Encryption (main.tf:82, CKV_AWS_173)**  
   Finding: Lambda environment variables are not encrypted, potentially exposing sensitive data.  
   Improvement: Enable encryption helpers or use KMS to encrypt environment variables.

10. **Lambda Function-Level Concurrent Execution Limit (main.tf:82 & 162, CKV_AWS_115)**  
    Finding: No concurrency limit is set on Lambda functions, which can lead to resource exhaustion.  
    Improvement: Set a reserved concurrency limit to control resource usage and prevent throttling.

11. **Lambda Inside a VPC (main.tf:82 & 162, CKV_AWS_117)**  
    Finding: Lambda functions are not configured inside a VPC, potentially exposing them to the public internet.  
    Improvement: Configure Lambda functions to run inside a VPC for better network security and access control.

12. **Lambda X-Ray Tracing Enabled (main.tf:82 & 162, CKV_AWS_50)**  
    Finding: X-Ray tracing is not enabled for Lambda functions, limiting observability and debugging capabilities.  
    Improvement: Enable AWS X-Ray tracing for Lambda functions to improve monitoring and troubleshooting.

13. **API Gateway Create Before Destroy (main.tf:186, CKV_AWS_237)**  
    Finding: API Gateway resources are not configured with create-before-destroy lifecycle, risking downtime during updates.  
    Improvement: Use lifecycle rules to create new API Gateway resources before destroying old ones to avoid service disruption.

14. **API Gateway Open Access (main.tf:203, 210, 217, CKV_AWS_59)**  
    Finding: API Gateway allows open access to backend resources, increasing risk of unauthorized access.  
    Improvement: Restrict API Gateway access using resource policies, authorization mechanisms, or IP whitelisting.

15. **API Gateway Request Validation (main.tf:203, 210, 217, CKV2_AWS_53)**  
    Finding: API Gateway request validation is not enabled, increasing risk of malformed or malicious requests.  
    Improvement: Enable request validation to ensure incoming requests conform to expected schemas.

16. **S3 Bucket Public Access Block (main.tf:19, CKV2_AWS_6)**  
    Finding: S3 bucket does not have a public access block, risking unintended public exposure.  
    Improvement: Enable S3 Public Access Block settings to prevent public access.

17. **S3 Bucket Event Notifications (main.tf:19, CKV2_AWS_62)**  
    Finding: S3 bucket does not have event notifications enabled, limiting automation and monitoring capabilities.  
    Improvement: Configure event notifications for key bucket events to trigger workflows or alerts.

18. **S3 Bucket Lifecycle Configuration (main.tf:19, CKV2_AWS_61)**  
    Finding: S3 bucket lacks lifecycle policies, which can lead to inefficient storage use and higher costs.  
    Improvement: Implement lifecycle policies to transition or expire objects based on age or other criteria.

19. **S3 Cross-Region Replication (main.tf:19, CKV_AWS_144)**  
    Finding: S3 bucket does not have cross-region replication enabled, risking data loss in region failure.  
    Improvement: Enable cross-region replication to improve data durability and disaster recovery.

20. **S3 Access Logging (main.tf:19, CKV_AWS_18)**  
    Finding: S3 bucket does not have access logging enabled, reducing auditability of access events.  
    Improvement: Enable access logging to track requests for security and compliance.

21. **S3 Versioning Enabled (main.tf:19, CKV_AWS_21)**  
    Finding: S3 bucket does not have versioning enabled, risking data loss from accidental deletes or overwrites.  
    Improvement: Enable versioning to preserve, retrieve, and restore every version of an object.

22. **S3 Bucket Encryption with KMS (main.tf:19, CKV_AWS_145)**  
    Finding: S3 bucket is not encrypted with KMS by default, potentially exposing data at rest.  
    Improvement: Enable default encryption using AWS KMS keys for stronger data protection.