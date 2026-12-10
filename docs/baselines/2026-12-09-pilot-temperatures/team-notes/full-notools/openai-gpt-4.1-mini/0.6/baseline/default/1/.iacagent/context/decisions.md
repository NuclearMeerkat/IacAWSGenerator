## ea167251-38f2-4189-b4c6-58bc7eed7b9f

- The API is internal so usage is about 10 thousand requests per month.
- Billing mode for DynamoDB is PAY_PER_REQUEST as per request.
- Lambda only needs permission to read/write the notes table.
- No VPC, KMS, NAT gateway, or code signing needed.

