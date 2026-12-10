## 3010bdf6-bfcc-4627-8f24-315cec95a576

- AWS provider pinned to version >= 5.0.0
- Project tag set to 'internal-notes-tool' in provider default_tags
- Lambda uses Python 3.12 runtime
- DynamoDB table named 'notes' has a hash key 'noteId'
- DynamoDB billing mode set to PAY_PER_REQUEST
- Lambda function handles both GET /health and POST /notes routes
- Lambda has IAM role with least privilege to read/write only the 'notes' table
- Lambda logs retention set to 7 days
- HTTP API Gateway (not REST) in region eu-central-1

