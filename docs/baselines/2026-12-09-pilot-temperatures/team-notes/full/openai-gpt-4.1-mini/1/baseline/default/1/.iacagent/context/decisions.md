## 4703b83a-f227-4659-be0a-2afa6ab68d36

- The internal notes tool will have a usage classified as 'internal', based on it being a team's internal tool with relatively low expected volume.
- Use a single AWS region eu-central-1 for all resources as requested.
- Single Lambda function using Python 3.12 runtime handles both GET /health and POST /notes routes linked to an HTTP API Gateway.
- DynamoDB table named 'notes' with a hash key 'noteId' and on-demand (pay per request) billing mode.
- Lambda function has IAM permissions scoped to only read and write the 'notes' DynamoDB table.
- Lambda logging retention set to 7 days.

