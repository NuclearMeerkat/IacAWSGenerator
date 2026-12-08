1. **DynamoDB Point in Time Recovery (CKV_AWS_28)**  
   Finding: Point in time recovery (PITR) is not enabled for the DynamoDB table, which means you cannot restore the table to any second in the preceding 35 days in case of accidental writes or deletes.  
   Improvement: Enable PITR on the DynamoDB table to ensure continuous backups and the ability to restore data to any point in time.

2. **DynamoDB Encryption with Customer Managed CMK (CKV_AWS_119)**  
   Finding: The DynamoDB table is not encrypted using a customer-managed AWS KMS key, which provides more control over encryption keys compared to AWS-managed keys.  
   Improvement: Configure the DynamoDB table to use a customer-managed KMS key for encryption to enhance security and key management control.

3. **SQS Queue Encryption (CKV_AWS_27)**  
   Finding: The SQS queue does not have encryption enabled, potentially exposing messages to unauthorized access.  
   Improvement: Enable server-side encryption (SSE) on the SQS queue using AWS KMS to protect messages at rest.

4. **Lambda Runtime Not Deprecated (CKV_AWS_363)**  
   Finding: The Lambda function is using a runtime that is deprecated or nearing end-of-life, which may lack security patches and updates.  
   Improvement: Update the Lambda function runtime to a supported and actively maintained version.

5. **Lambda Code-Signing Validation (CKV_AWS_272)**  
   Finding: The Lambda function is not configured to validate code-signing, which helps ensure only trusted code is deployed.  
   Improvement: Enable code-signing validation on the Lambda function to verify the integrity and origin of the deployment package.

6. **Lambda Dead Letter Queue (CKV_AWS_116)**  
   Finding: The Lambda function is not configured with a Dead Letter Queue (DLQ), which helps capture failed event invocations for troubleshooting.  
   Improvement: Configure a DLQ (SQS or SNS) for the Lambda function to handle failed executions and improve reliability.

7. **Lambda Concurrent Execution Limit (CKV_AWS_115)**  
   Finding: The Lambda function does not have a function-level concurrency limit set, which can lead to resource exhaustion or throttling.  
   Improvement: Set a reserved concurrency limit on the Lambda function to control the maximum number of concurrent executions.

8. **Lambda Inside a VPC (CKV_AWS_117)**  
   Finding: The Lambda function is not configured to run inside a VPC, which may be required for accessing private resources securely.  
   Improvement: Configure the Lambda function to run within a VPC if it needs to access resources that are not publicly accessible.

9. **Lambda X-Ray Tracing Enabled (CKV_AWS_50)**  
   Finding: AWS X-Ray tracing is not enabled for the Lambda function, limiting observability and debugging capabilities.  
   Improvement: Enable X-Ray tracing on the Lambda function to gain insights into performance and troubleshoot issues.

10. **CloudWatch Log Group Encryption (CKV_AWS_158)**  
    Finding: The CloudWatch Log Group is not encrypted with KMS, which may expose logs to unauthorized access.  
    Improvement: Enable KMS encryption on CloudWatch Log Groups to protect log data at rest.

11. **CloudWatch Log Retention (CKV_AWS_338)**  
    Finding: CloudWatch Log Groups do not retain logs for at least one year, risking loss of important historical log data.  
    Improvement: Configure log retention policies to keep logs for a minimum of 365 days for compliance and troubleshooting.

12. **API Gateway Create Before Destroy (CKV_AWS_237)**  
    Finding: The API Gateway resource is not configured with create-before-destroy lifecycle, which can cause downtime during updates.  
    Improvement: Use the create_before_destroy lifecycle setting to ensure new API Gateway resources are created before old ones are destroyed.

13. **API Gateway Open Access to Backend (CKV_AWS_59)**  
    Finding: The API Gateway allows open access to backend resources, potentially exposing them to unauthorized users.  
    Improvement: Restrict access by implementing authorization mechanisms such as IAM roles, API keys, or authorizers.

14. **API Gateway Request Validation (CKV2_AWS_53)**  
    Finding: API Gateway request validation is not enabled, increasing the risk of invalid or malicious requests reaching backend services.  
    Improvement: Enable request validation on API Gateway to enforce schema and parameter checks on incoming requests.

15. **S3 Bucket Event Notifications (CKV2_AWS_62)**  
    Finding: The S3 bucket does not have event notifications enabled, which can limit automation and monitoring capabilities.  
    Improvement: Configure event notifications on the S3 bucket to trigger workflows or alerts on object-level changes.

16. **S3 Bucket Public Access Block (CKV2_AWS_6)**  
    Finding: The S3 bucket does not have a public access block enabled, risking unintended public exposure of data.  
    Improvement: Enable S3 Block Public Access settings to prevent public access to the bucket and its objects.

17. **S3 Bucket Lifecycle Configuration (CKV2_AWS_61)**  
    Finding: The S3 bucket lacks lifecycle policies, which can lead to inefficient storage management and higher costs.  
    Improvement: Define lifecycle rules to transition or expire objects based on age or other criteria.

18. **S3 Bucket Access Logging (CKV_AWS_18)**  
    Finding: Access logging is not enabled on the S3 bucket, limiting audit and access tracking capabilities.  
    Improvement: Enable access logging to capture detailed records of requests made to the bucket.

19. **S3 Bucket Cross-Region Replication (CKV_AWS_144)**  
    Finding: Cross-region replication is not enabled on the S3 bucket, which reduces data durability and disaster recovery options.  
    Improvement: Enable cross-region replication to replicate objects to another region for redundancy.

20. **S3 Bucket Versioning (CKV_AWS_21)**  
    Finding: Versioning is not enabled on the S3 bucket, which increases the risk of accidental data loss or overwrites.  
    Improvement: Enable versioning to preserve, retrieve, and restore every version of every object in the bucket.

21. **S3 Bucket Encryption with KMS (CKV_AWS_145)**  
    Finding: The S3 bucket is not encrypted by default with a KMS key, potentially exposing data at rest.  
    Improvement: Enable default encryption on the bucket using a customer-managed KMS key for stronger security controls.