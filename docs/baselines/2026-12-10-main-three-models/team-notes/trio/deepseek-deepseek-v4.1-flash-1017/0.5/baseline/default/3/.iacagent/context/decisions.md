## a6416766-5763-469a-8faf-b19ffe2a925d

- Load is internal: about 10k requests and 1 GB a month, so DynamoDB stays on-demand and no caching or provisioned capacity is added.
- One Python 3.12 Lambda backs both routes through a single API Gateway HTTP API (payload format 2.0) integration; the handler branches on route key.
- The handler source is written small and inline; application logic is not checked by this tool.
- No authentication or authorizer is added because the request does not ask for one; the API is treated as internal-only.
- No VPC, NAT gateway, KMS key, or code signing is added, since the prompt asks for none of them.
- Lambda execution role is scoped to the notes table only (PutItem/GetItem/UpdateItem/Query/Scan on that table ARN), plus the basic CloudWatch Logs permissions AWS attaches for logging.
- Log retention of 7 days is set on an explicitly managed CloudWatch log group named /aws/lambda/<function>.
- Table name is fixed as notes with hash key noteId (string), billing mode PAY_PER_REQUEST.

