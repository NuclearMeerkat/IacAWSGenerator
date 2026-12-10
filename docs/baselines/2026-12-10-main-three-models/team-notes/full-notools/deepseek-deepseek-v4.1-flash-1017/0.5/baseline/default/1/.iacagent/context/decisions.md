## 6a23d34d-81a3-4ab7-a162-f1c1f22137a3

- Internal notes tool: usage tier internal (~10k requests, 1 GB/month).
- DynamoDB table `notes` uses on-demand (PAY_PER_REQUEST) billing and hash key `noteId` (string), no sort key and no GSIs.
- The Lambda's IAM role is scoped to only the actions it needs on that one table (GetItem, PutItem, and Query/Scan only if the handler requires them) plus basic CloudWatch Logs write permissions.
- Log retention of 7 days is set on an explicitly managed CloudWatch log group for the function rather than left to the implicit default.
- Lambda runs outside a VPC, since nothing in the request needs private networking.
- No KMS key, code signing, custom domain, or stage throttling is added; the HTTP API uses the default `$default` stage with auto-deploy.
- Handler code for both routes is included as a small inline Python 3.12 file; application logic is not checked by this tool.

