The configuration matches the stated requirements and introduces no extra fixed-fee service. Nothing here has a true monthly minimum at zero use, but DynamoDB on-demand still bills storage per GB-month for any notes retained, and CloudWatch Logs bills storage for log data retained for 7 days; those accrue while data/logs exist even without requests. Costs that appear only with use are HTTP API requests, Lambda invocations/duration, DynamoDB read/write request units, and CloudWatch Logs ingestion; the IAM role/policy is free. With no request volume stated, the biggest bill driver is request volume: each POST /notes adds API Gateway request + Lambda invoke/duration + DynamoDB write + log ingestion, while GET /health adds API Gateway + Lambda + logs but no DynamoDB. Any dollar figure would be an estimate because no cost tool or real price check was provided.

REVISE: aws_apigatewayv2_route — set `authorization_type = "AWS_IAM"` on both the `health` and `notes` routes.

**DynamoDB table `notes` (main.tf:32)**
- CKV_AWS_28 (PITR): asks for point-in-time recovery. Internal notes, on-demand table — losing a note is inconvenient, not costly. Does not matter here.
- CKV_AWS_119 (customer-managed KMS CMK): asks for a CMK. The table holds internal notes, nothing sensitive, and DynamoDB is encrypted at rest with an AWS-owned key by default. Does not apply.

**CloudWatch log group (main.tf:87)**
- CKV_AWS_158 (KMS encryption): logs are request metadata, no secrets. Does not apply.
- CKV_AWS_338 (≥1 year retention): directly conflicts with the stated 7-day requirement. The requirement wins; does not apply.

**Lambda `notes-handler` (main.tf:96)**
- CKV_AWS_272 (code signing): internal tool, no supply-chain requirement. Does not apply.
- CKV_AWS_116 (DLQ): API Gateway invokes this function synchronously; DLQs are for async invocations. Does not apply.
- CKV_AWS_173 (env var encryption): the only env var is the table name, not a secret. Does not apply.
- CKV_AWS_115 (reserved concurrency): a cost guardrail, not a security control; not required. Does not apply.
- CKV_AWS_117 (VPC): the function reaches DynamoDB over AWS public endpoints; no VPC needed. Does not apply.
- CKV_AWS_50 (X-Ray): observability nicety, not required. Does not apply.

**API Gateway routes (main.tf:133, main.tf:139)**
- CKV_AWS_309 (route authorization): HTTP API routes default to no auth and the endpoint is internet-reachable, so anyone with the URL can POST/read notes. This matters. Fix is the single `authorization_type` attribute on each route (AWS_IAM fits an internal team tool; clients sign with their IAM credentials).

**API Gateway stage `$default` (main.tf:145)**
- CKV_AWS_76 (access logging): useful for debugging but not required for an internal tool. Optional; does not block.