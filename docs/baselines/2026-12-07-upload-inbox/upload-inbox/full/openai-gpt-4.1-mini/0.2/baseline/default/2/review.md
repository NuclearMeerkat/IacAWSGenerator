1. **SQS Queue Encryption (CKV_AWS_27)**  
   Finding: The SQS queue does not have encryption enabled, which means data stored in the queue is not protected at rest.  
   Improvement: Enable server-side encryption (SSE) on the SQS queue using AWS-managed or customer-managed KMS keys to secure data.

2. **DynamoDB Point in Time Recovery (CKV_AWS_28)**  
   Finding: Point in time recovery (PITR) is not enabled on the DynamoDB table, risking data loss in case of accidental deletes or updates.  
   Improvement: Enable PITR on the DynamoDB table to allow recovery of data to any point within the last 35 days.

3. **DynamoDB Encryption with Customer Managed CMK (CKV_AWS_119)**  
   Finding: The DynamoDB table is not encrypted using a customer-managed KMS key, which provides more control over encryption keys.  
   Improvement: Configure the DynamoDB table to use a customer-managed KMS key for encryption instead of the default AWS-managed key.

4. **Lambda Runtime Not Deprecated (CKV_AWS_363)**  
   Finding: The Lambda function is using a deprecated runtime, which may lead to security and compatibility issues.  
   Improvement: Update the Lambda function to use a supported and current runtime version.

5. **Lambda Code-Signing Validation (CKV_AWS_272)**  
   Finding: The Lambda function is not configured to validate code-signing, which helps ensure only trusted code is deployed.  
   Improvement: Enable code-signing validation on the Lambda function to verify the integrity and origin of the deployment package.

6. **Lambda Dead Letter Queue (CKV_AWS_116)**  
   Finding: The Lambda function lacks a Dead Letter Queue (DLQ), which is important for capturing failed event processing.  
   Improvement: Configure a DLQ (SQS or SNS) for the Lambda function to handle failed invocations.

7. **Lambda Environment Variable Encryption (CKV_AWS_173)**  
   Finding: Environment variables in the Lambda function are not encrypted, potentially exposing sensitive data.  
   Improvement: Use AWS Lambda environment variable encryption with KMS to protect sensitive information.

8. **Lambda Function-Level Concurrent Execution Limit (CKV_AWS_115)**  
   Finding: The Lambda function does not have a configured concurrency limit, which can lead to resource exhaustion.  
   Improvement: Set a reserved concurrency limit on the Lambda function to control the maximum number of concurrent executions.

9. **Lambda Function Inside VPC (CKV_AWS_117)**  
   Finding: The Lambda function is not configured to run inside a VPC, which may limit access to private resources.  
   Improvement: Configure the Lambda function to run inside a VPC if it needs to access resources in private subnets.

10. **Lambda X-Ray Tracing Enabled (CKV_AWS_50)**  
    Finding: X-Ray tracing is not enabled for the Lambda function, limiting observability and debugging capabilities.  
    Improvement: Enable AWS X-Ray tracing on the Lambda function for better monitoring and troubleshooting.

11. **CloudWatch Log Group Encryption (CKV_AWS_158)**  
    Finding: CloudWatch Log Groups are not encrypted with KMS, risking exposure of sensitive log data.  
    Improvement: Enable KMS encryption on CloudWatch Log Groups to protect log data at rest.

12. **CloudWatch Log Retention (CKV_AWS_338)**  
    Finding: CloudWatch Log Groups do not retain logs for at least one year, which may affect compliance and auditing.  
    Improvement: Set the retention period of CloudWatch Log Groups to at least 365 days.

13. **API Gateway Create Before Destroy (CKV_AWS_237)**  
    Finding: The API Gateway resource is not configured with create_before_destroy, which can cause downtime during updates.  
    Improvement: Enable create_before_destroy lifecycle setting to ensure smooth resource replacement without downtime.

14. **API Gateway Open Access to Backend (CKV_AWS_59)**  
    Finding: API Gateway allows open access to backend resources, increasing the risk of unauthorized access.  
    Improvement: Restrict access using resource policies, authorization mechanisms, or IP whitelisting.

15. **API Gateway Deployment Create Before Destroy (CKV_AWS_217)**  
    Finding: API Gateway deployments are not configured with create_before_destroy, risking downtime during redeployments.  
    Improvement: Use create_before_destroy lifecycle to avoid service interruptions during deployment updates.

16. **API Gateway Access Logging Enabled (CKV_AWS_76)**  
    Finding: Access logging is not enabled on the API Gateway, limiting visibility into API usage and security events.  
    Improvement: Enable access logging with appropriate log format and destination.

17. **API Gateway Caching Enabled (CKV_AWS_120)**  
    Finding: API Gateway caching is not enabled, which can impact performance and increase backend load.  
    Improvement: Enable caching on API Gateway stages to improve response times and reduce backend calls.

18. **API Gateway X-Ray Tracing Enabled (CKV_AWS_73)**  
    Finding: X-Ray tracing is not enabled on the API Gateway, reducing observability.  
    Improvement: Enable X-Ray tracing on API Gateway for detailed request tracing.

19. **API Gateway Stage Logging Level Defined (CKV2_AWS_4)**  
    Finding: The API Gateway stage does not have an appropriate logging level defined, limiting log granularity.  
    Improvement: Set the logging level (e.g., INFO, ERROR) on the API Gateway stage to capture relevant logs.

20. **API Gateway Client Certificate Authentication (CKV2_AWS_51)**  
    Finding: API Gateway endpoints do not use client certificate authentication, which can enhance security.  
    Improvement: Enable client certificate authentication to verify clients calling the API Gateway.

21. **API Gateway Request Validation (CKV2_AWS_53)**  
    Finding: API Gateway request validation is not enabled, increasing the risk of invalid or malicious requests reaching backend.  
    Improvement: Enable request validation on API Gateway methods to enforce schema and parameter checks.

22. **Public API Gateway Protected by WAF (CKV2_AWS_29)**  
    Finding: Public API Gateway endpoints are not protected by AWS WAF, exposing them to web attacks.  
    Improvement: Attach AWS WAF to API Gateway stages to protect against common web exploits.

23. **S3 Bucket Event Notifications Enabled (CKV2_AWS_62)**  
    Finding: S3 buckets do not have event notifications enabled, limiting automation and event-driven workflows.  
    Improvement: Configure event notifications for relevant S3 bucket events to trigger downstream processes.

24. **S3 Bucket Public Access Block (CKV2_AWS_6)**  
    Finding: S3 buckets do not have public access blocks enabled, risking unintended public exposure.  
    Improvement: Enable S3 Block Public Access settings to prevent public access to buckets and objects.

25. **S3 Bucket Lifecycle Configuration (CKV2_AWS_61)**  
    Finding: S3 buckets lack lifecycle policies, which can lead to inefficient storage management and higher costs.  
    Improvement: Define lifecycle rules to transition or expire objects based on age or other criteria.

26. **S3 Bucket Access Logging Enabled (CKV_AWS_18)**  
    Finding: Access logging is not enabled on S3 buckets, reducing auditability of access events.  
    Improvement: Enable S3 access logging to capture detailed access records.

27. **S3 Bucket Cross-Region Replication Enabled (CKV_AWS_144)**  
    Finding: Cross-region replication is not enabled on S3 buckets, limiting disaster recovery capabilities.  
    Improvement: Configure cross-region replication to replicate objects to another region for resilience.

28. **S3 Bucket Versioning Enabled (CKV_AWS_21)**  
    Finding: Versioning is not enabled on S3 buckets, risking data loss or overwrites without recovery options.  
    Improvement: Enable versioning on S3 buckets to preserve, retrieve, and restore every version of every object.

29. **S3 Bucket Encryption with KMS by Default (CKV_AWS_145)**  
    Finding: S3 buckets are not encrypted by default using KMS, risking data exposure at rest.  
    Improvement: Enable default encryption on S3 buckets using AWS KMS customer-managed keys for stronger security.