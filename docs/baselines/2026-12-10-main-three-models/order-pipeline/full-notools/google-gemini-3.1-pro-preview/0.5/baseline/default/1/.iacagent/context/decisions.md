## 55667dbc-4973-4673-aebf-686ce1641db6

- DynamoDB hash key orderId is of type String.
- S3 bucket names must be globally unique, so a random suffix may be added to 'order-receipts' to ensure creation succeeds.
- Application logic inside the Python Lambdas is not checked.

