## 5b8013e5-2229-4bf5-9370-e63770f213b1

- AWS provider pinned to >= 5.0.0
- Project tag set to 'internal-notes-tool'
- Lambda runtime is python3.12
- DynamoDB table named 'notes' with hash key 'noteId'
- DynamoDB billing mode is PAY_PER_REQUEST
- Lambda log retention is 7 days
- HTTP API Gateway with routes GET /health and POST /notes
- One Lambda function handles both routes
- Lambda IAM role has least privilege to read/write only the 'notes' table

