## 58a9b2cb-7f0f-4af3-be6b-d97aaa5af2e4

- Use eu-central-1 as requested.
- Use a REGIONAL API Gateway REST API with public NONE authorization for the two routes.
- Use SQS maxReceiveCount 3 for the orders-dlq redrive policy.
- Use batch size 10 for the SQS-to-Lambda event source mapping.
- Use Python 3.12 Lambda runtimes and 14-day CloudWatch log retention.
- Tag resources with Project via provider default_tags and add Name tags where supported.

