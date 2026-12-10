## 650a0953-2c96-4c3f-b5dc-894e07c139a1

- Usage is set to internal based on the request specifying an internal notes tool.
- Configured API Gateway as an HTTP API (v2) with a single Lambda integration for both routes.
- Restricted Lambda IAM permissions specifically to read and write actions on the 'notes' DynamoDB table.
- Set CloudWatch log group retention for the Lambda function to 7 days.

