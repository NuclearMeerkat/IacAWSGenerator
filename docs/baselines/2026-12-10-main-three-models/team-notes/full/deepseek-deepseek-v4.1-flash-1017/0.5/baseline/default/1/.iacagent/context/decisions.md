## abb8b2d2-5236-46c9-8484-4768a6331921

- Load is internal: roughly 10 thousand requests and 1 GB per month, so no provisioned concurrency, caching, or VPC is included.
- API Gateway HTTP API (v2) with a single Lambda proxy integration on the $default stage serves both routes; payload format version 2.0.
- The Lambda function uses the Python 3.12 runtime with a small handler stub that answers GET /health and writes POST /notes items to DynamoDB; application logic is not checked by this tool.
- DynamoDB table is named notes with hash key noteId (string) and PAY_PER_REQUEST billing, in eu-central-1.
- The Lambda execution role is scoped to only dynamodb:PutItem and dynamodb:GetItem (plus the minimum needed for the routes) on the notes table ARN, and to writing its own CloudWatch log stream.
- A dedicated CloudWatch log group for the Lambda is created with 7-day retention rather than relying on the implicit log group.
- No VPC, KMS key, NAT gateway, or code signing is added because the request does not ask for them.
- Region for all resources is eu-central-1.

