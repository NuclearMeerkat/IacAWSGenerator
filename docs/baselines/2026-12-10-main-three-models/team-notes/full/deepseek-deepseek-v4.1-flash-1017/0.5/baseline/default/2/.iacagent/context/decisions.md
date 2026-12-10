## 31e89206-006f-4e9b-a84e-a0b87b562ee3

- Load is internal: a team notes tool, about 10 thousand requests and 1 GB a month.
- A single Python 3.12 Lambda is the integration for both routes; it dispatches on the HTTP method and path rather than using two functions.
- The DynamoDB table is created by this configuration with hash key noteId and on-demand (PAY_PER_REQUEST) billing, since the request says billed per request.
- The Lambda's execution role is scoped to only the actions it needs on the notes table (PutItem, GetItem, and Query/Scan on that table's ARN), with no other AWS permissions beyond writing its own logs.
- Log retention of 7 days is set on the Lambda's CloudWatch log group; no VPC, KMS key, NAT gateway, or code signing is added because the request does not ask for them.
- Handler source is included so the routes resolve, but application logic is not checked by this tool.

