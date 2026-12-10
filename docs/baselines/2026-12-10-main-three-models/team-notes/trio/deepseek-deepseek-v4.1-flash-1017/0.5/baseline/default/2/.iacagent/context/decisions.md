## 7d6905cc-5daa-4099-aa86-c317e93da825

- Load is internal: about 10k requests and 1 GB per month, since the tool is for the team's own use.
- A single Lambda function handles both routes via a small Python 3.12 handler that dispatches on the HTTP method and path; application logic is not checked by this tool.
- The Lambda's execution role is scoped to only the notes table's read/write actions plus writing its own CloudWatch logs.
- DynamoDB table notes uses noteId as the hash key only (no sort key) and on-demand (PAY_PER_REQUEST) billing.
- Lambda logs go to a CloudWatch log group with 7-day retention.

