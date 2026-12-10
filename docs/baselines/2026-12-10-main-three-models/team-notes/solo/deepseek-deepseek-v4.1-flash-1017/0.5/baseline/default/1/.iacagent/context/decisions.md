## 37f4c5a8-3043-4d2d-ae51-7008381765a2

- AWS region is eu-central-1.
- The DynamoDB table is named notes with hash key noteId and uses PAY_PER_REQUEST billing.
- The Lambda function is named notes-api and uses the python3.12 runtime.
- The HTTP API uses the $default stage with auto_deploy enabled and no authorizer.
- The Lambda accepts POST /notes JSON with optional note and title fields, generates noteId, and stores createdAt.
- IAM grants only dynamodb:GetItem and dynamodb:PutItem on the notes table, plus CloudWatch Logs write permissions for the Lambda log group.
- Project tag is internal-notes; Name tags are added only where supported.

