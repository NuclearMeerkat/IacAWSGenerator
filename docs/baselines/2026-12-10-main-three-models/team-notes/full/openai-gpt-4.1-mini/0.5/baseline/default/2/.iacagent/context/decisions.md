## 3526506c-43ff-4c4d-84b1-6745709fd405

- Use eu-central-1 as the AWS region as requested.
- The usage is small as this is an internal notes tool with no specified load.
- The DynamoDB table 'notes' uses on-demand (pay per request) billing as requested.
- The Lambda function uses Python 3.12 runtime as requested.
- The Lambda function permissions are restricted to read and write only the 'notes' DynamoDB table.
- The HTTP API has two routes: GET /health and POST /notes, both handled by the same Lambda.
- Lambda logs retention is set to 7 days as requested.

