## 5989d444-07a9-4cb1-98d2-147109f96791

- The internal notes tool is for team use, so usage is small load.
- The AWS region is eu-central-1 as specified.
- The Lambda function uses Python 3.12 runtime.
- The DynamoDB table 'notes' uses on-demand billing (pay per request).
- The Lambda function's IAM role is restricted to read and write access only to the 'notes' table.
- The HTTP API has two routes: GET /health and POST /notes, handled by one Lambda function.
- Lambda logs retention is set to 7 days.
- The Terraform configuration is missing a declared input variable 'region' but the region is fixed as 'eu-central-1' in the provider block, so no variable is needed.

