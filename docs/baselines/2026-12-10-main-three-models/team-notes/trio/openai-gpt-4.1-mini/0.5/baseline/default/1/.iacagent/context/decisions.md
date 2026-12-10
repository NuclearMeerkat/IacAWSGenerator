## 86086dec-0ff9-4388-8088-f84a6278191a

- Use eu-central-1 as the AWS region as requested.
- The usage load is small, suitable for an internal tool.
- The Lambda function uses an execution role with permissions limited to read/write on the specified DynamoDB table only.
- Logs retention of 7 days is set on the Lambda function's CloudWatch log group.

