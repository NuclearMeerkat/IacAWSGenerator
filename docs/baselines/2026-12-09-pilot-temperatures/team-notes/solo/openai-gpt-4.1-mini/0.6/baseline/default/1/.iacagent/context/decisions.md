## f2505e7f-09cc-4f8d-bdaf-f3dfb31d5c7f

- AWS provider pinned to >= 5.0.0
- Project tag set to 'internal-notes' in provider default_tags
- Lambda handler file named handler.py
- DynamoDB table named 'notes' with 'noteId' as hash key
- DynamoDB billing mode set to PAY_PER_REQUEST
- Lambda logs retention set to 7 days
- Python 3.12 runtime for Lambda
- One Lambda function serves both GET /health and POST /notes routes
- Least privilege IAM for Lambda to only read/write the DynamoDB table
- No public access to DynamoDB table
- HTTP API Gateway with routes GET /health and POST /notes

