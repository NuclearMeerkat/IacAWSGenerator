## 3b34759b-6128-41aa-82af-08768dff9596

- Use AWS Lambda with Python 3.12 runtime as requested.
- Use DynamoDB with PAY_PER_REQUEST billing mode as requested.
- CloudWatch Logs retention set to 7 days as requested.
- API Gateway HTTP API with two routes: GET /health and POST /notes, integrated with the single Lambda.
- IAM role for Lambda limited to read/write access to the 'notes' DynamoDB table only.
- Region set to eu-central-1 as requested.
- Usage set to small as this is an internal tool.
- The Lambda deployment package file 'lambda_function_payload.zip' must be provided separately by the user, as the Terraform configuration references it but it is not created by Terraform.

