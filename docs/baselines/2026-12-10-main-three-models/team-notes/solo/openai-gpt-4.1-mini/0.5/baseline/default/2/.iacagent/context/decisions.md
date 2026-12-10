## 20d0b049-2842-4783-bd2c-05626ede586b

- AWS provider pinned to >= 5.0.0
- Project tag set to 'internal-notes'
- Lambda runtime is python3.12
- DynamoDB table named 'notes' with noteId as hash key
- API Gateway HTTP API with routes GET /health and POST /notes
- One Lambda function handles both routes
- Lambda has IAM policy to only read/write the DynamoDB table
- Lambda logs retention set to 7 days
- DynamoDB billing mode is PAY_PER_REQUEST

