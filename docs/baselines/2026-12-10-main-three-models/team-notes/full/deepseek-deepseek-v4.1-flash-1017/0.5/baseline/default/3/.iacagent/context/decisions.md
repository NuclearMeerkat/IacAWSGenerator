## 8f465a30-f0c9-480d-80b0-5477127665a8

- Internal team tool, so usage is internal (~10k requests and 1 GB per month).
- Single region eu-central-1 for all resources.
- HTTP API (API Gateway v2) with a default stage and auto-deploy, using Lambda proxy integrations for GET /health and POST /notes.
- One Python 3.12 Lambda function handles both routes; a small handler is included in the configuration and its application logic is not checked.
- DynamoDB table notes uses on-demand (PAY_PER_REQUEST) billing with hash key noteId (string).
- Lambda execution role is scoped to read/write actions on the notes table ARN only, plus CloudWatch Logs permissions for its own log group.
- Lambda log group retention is 7 days.
- No VPC, KMS key, NAT gateway, or code signing, since the request does not ask for them.

