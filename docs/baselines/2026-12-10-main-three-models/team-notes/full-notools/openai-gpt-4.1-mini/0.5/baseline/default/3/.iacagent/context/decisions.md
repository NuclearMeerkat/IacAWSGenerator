## 64054c19-e3f0-4aa8-b69a-b5a83bd8287f

- Using eu-central-1 as the AWS region as specified.
- The usage load is small since this is an internal tool.
- The Lambda function's execution role will have permissions limited to read/write on the notes DynamoDB table only.
- DynamoDB billing mode will be on-demand (per request) as requested.
- Lambda logs retention set to 7 days as requested.
- The AWS region is set explicitly in the provider block as eu-central-1, so no input variable for region is needed.

