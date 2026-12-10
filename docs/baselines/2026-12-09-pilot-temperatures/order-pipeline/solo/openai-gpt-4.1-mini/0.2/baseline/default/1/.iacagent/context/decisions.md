## 745a0e51-ea1a-456d-ae99-93573c465970

- Lambda source code files are named post_order.py, process_order.py, and get_order.py respectively.
- Lambda log retention is set to 14 days via aws_cloudwatch_log_group resource.
- SQS queue redrive policy uses maxReceiveCount = 3 as failure threshold.
- All resources are tagged with Project = "order-backend" in provider default_tags.
- Python 3.12 runtime is specified as "python3.12" in Lambda functions.

