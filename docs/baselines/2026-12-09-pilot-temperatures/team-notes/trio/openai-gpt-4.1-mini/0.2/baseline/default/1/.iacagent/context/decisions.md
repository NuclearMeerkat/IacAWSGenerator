## a1a0cc88-a283-40dc-b37d-6f4e964f5f3c

- The HTTP API will use AWS API Gateway HTTP API type.
- The DynamoDB table 'notes' will have 'noteId' as the partition key (hash key) only.
- Lambda function runtime is Python 3.12.
- Lambda function will have IAM permissions limited to read and write the 'notes' DynamoDB table.
- Logs retention for Lambda is set to 7 days.
- Billing mode for DynamoDB is PAY_PER_REQUEST.

