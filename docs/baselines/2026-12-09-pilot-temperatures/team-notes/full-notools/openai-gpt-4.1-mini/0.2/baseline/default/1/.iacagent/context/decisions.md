## 22ddc93f-70b8-4364-b19d-6459d010e3f0

- The internal notes tool is for team use only, so usage is small.
- The DynamoDB table uses on-demand billing (pay per request) as requested.
- The Lambda function uses Python 3.12 runtime.
- The HTTP API uses two routes: GET /health and POST /notes, both handled by the same Lambda.
- Lambda logs retention is set to 7 days as requested.
- The Lambda function has IAM permissions limited to read and write the notes DynamoDB table only.
- The region is fixed to eu-central-1 as requested, so no input variable for region is needed.

