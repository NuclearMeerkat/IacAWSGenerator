## b120816f-e195-418a-9686-ea32fe1854ef

- POST /orders Lambda requires permissions to send messages to the orders SQS queue.
- The SQS queue consumer Lambda needs permission to read from the orders queue, write to DynamoDB table orders, and put objects in the order-receipts S3 bucket.
- The GET /orders/{id} Lambda needs permission to read from the DynamoDB orders table.
- CloudWatch log groups for each Lambda function will be set with retention of 14 days.
- Provider default_tags will set Project = "order-backend".
- Region is eu-central-1 as requested.
- Each Lambda's deployment package is built from a handler.py source file specific to its function.

