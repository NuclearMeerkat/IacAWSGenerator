## 16831fcd-5295-43c9-a165-460e3e4748eb

- Load is about 1 million requests and 50 GB a month, so usage is set to small.
- The three Python 3.12 Lambda functions need handler source files in the configuration; those handlers are written as small stubs and application logic is not checked.
- The S3 bucket is created with the requested name order-receipts; if that globally unique name is already taken, a short suffix is appended and the name is exposed as an output.
- The API Gateway REST API is regional, with POST /orders and GET /orders/{id} integrated to their Lambdas through Lambda proxy integration.
- The SQS queue orders has a redrive policy pointing at orders-dlq with maxReceiveCount 3, and the consumer Lambda deletes messages only after a successful write.
- Each Lambda gets its own IAM role: the POST handler may send to orders only, the consumer may receive/delete from orders, write to the orders table, and put objects in order-receipts, and the GET handler may read the orders table only.
- Log groups are created explicitly for each Lambda with 14-day retention so the retention is not left at never-expire.
- No VPC, NAT gateway, KMS key, or CloudFront is created, and DynamoDB uses on-demand billing as requested.

