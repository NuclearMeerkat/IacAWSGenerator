## b8b682c1-eb1e-4e46-88a7-20b0bbfda97a

- Load is internal: about 10k requests and 1 GB a month, matching an internal team notes tool.
- A single Python 3.12 Lambda handles both GET /health and POST /notes, routed by the HTTP API integration.
- The Lambda's execution role is scoped to only the notes table's actions (GetItem, PutItem, and the read/write set the handler needs) with no other AWS permissions.
- DynamoDB table notes uses noteId as the hash key and on-demand (PAY_PER_REQUEST) billing.
- Lambda log group is created with 7-day retention; no VPC, KMS key, NAT gateway, or code signing is included since the request does not ask for them.
- Application logic inside the Lambda handler is not checked by this tool.

