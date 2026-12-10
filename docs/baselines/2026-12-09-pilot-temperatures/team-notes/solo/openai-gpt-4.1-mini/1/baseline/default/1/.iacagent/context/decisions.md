## bcb395de-9082-4cb1-9b99-224e9df80880

- AWS provider pinned to >= 5.0.0
- Lambda runtime is python3.12
- DynamoDB table named 'notes' with partition key 'noteId' of type String
- Lambda has permissions scoped to only read/write the DynamoDB table
- API Gateway HTTP API with two routes: GET /health and POST /notes
- Lambda logs retention set to 7 days
- Lambda deployment package source in handler.py

