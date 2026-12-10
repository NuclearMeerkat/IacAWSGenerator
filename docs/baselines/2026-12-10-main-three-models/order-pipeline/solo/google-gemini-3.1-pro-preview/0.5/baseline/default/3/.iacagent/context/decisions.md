## 4c42c1ef-854c-4933-b09b-5d381ce59e66

- The API Gateway is deployed to a stage named 'prod'.
- Dummy Python code is provided for the Lambda handlers to allow Terraform to build the deployment packages.
- The S3 bucket name 'order-receipts' might need to be globally unique in a real environment, but is used exactly as requested.
- The API Gateway uses AWS_PROXY integration for the Lambda functions.

