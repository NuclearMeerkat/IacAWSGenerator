## 8d143f9a-aa55-4cce-943c-dfd8802d4dc4

- Use AWS Lambda execution role with least privilege to allow read/write access only to the DynamoDB table named notes.
- Use DynamoDB on-demand billing mode as 'billed per request' means on-demand capacity.
- Use AWS Lambda default log group retention of 7 days for logs.
- Use AWS region eu-central-1 as requested.
- Use a single Lambda function in Python 3.12 runtime to handle both GET /health and POST /notes routes in HTTP API.
- The variable 'region' is not declared; the provider block hardcodes region 'eu-central-1', so references to var.region in IAM policy should be replaced with 'eu-central-1' to fix the undeclared variable error.

