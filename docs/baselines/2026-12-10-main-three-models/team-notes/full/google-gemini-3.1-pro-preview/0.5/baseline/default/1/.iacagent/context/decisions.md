## 3d0ed896-bd6b-450e-93ff-301a44e92e71

- Using API Gateway v2 (HTTP API) with a default stage and auto-deployment.
- The Lambda function will be granted an IAM role with AWSLambdaBasicExecutionRole for logging and an inline policy or specific attachment for dynamodb:PutItem, dynamodb:GetItem, etc., restricted to the 'notes' table.
- DynamoDB table billing mode set to PAY_PER_REQUEST as requested.
- Assuming placeholder Python code will be generated for the Lambda function.

