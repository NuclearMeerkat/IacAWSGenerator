## e87fac0f-7f8a-4f24-bd04-31947d9a5b79

- Load is internal: about 10k requests and 1 GB a month, since this is a team-internal notes tool.
- A single Lambda function handles both routes, with API Gateway HTTP API routes GET /health and POST /notes integrated to it via AWS_PROXY payloads.
- DynamoDB table notes uses noteId as its hash key, on-demand (PAY_PER_REQUEST) billing, in eu-central-1.
- The Lambda execution role is scoped to read/write actions on the notes table and its indexes only, plus the CloudWatch Logs permissions needed to write its own log stream.
- The Lambda's log group is created explicitly with 7-day retention so logs are not kept indefinitely.
- No VPC, KMS key, NAT gateway, or code signing is added because the request does not ask for them.
- Handler source for the two routes is included so the configuration has something to deploy; application logic is not checked by this tool.

