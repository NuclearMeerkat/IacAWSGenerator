No cost-tool result was provided, so the figures here are estimates. This configuration has no standing monthly charge: IAM roles, Lambda functions, SQS queues, the DynamoDB on-demand table, the private S3 bucket, API Gateway REST API, and the explicit CloudWatch log groups do not bill a fixed fee when idle; S3, DynamoDB, and CloudWatch bill only for stored data, and API Gateway, Lambda, SQS, DynamoDB, S3, and CloudWatch bill only with use. At about 1 million requests/month, the largest line is likely API Gateway REST request charges (roughly a few dollars per million), followed by S3 PUT requests for receipts if POST traffic is a large share, then Lambda invocation/duration and SQS/DynamoDB/CloudWatch usage; Lambda duration would move the bill most if handlers are slow or memory is raised. No VPC, NAT gateway, KMS key, or CloudFront is configured, so none of those add cost.

REVISE: `aws_dynamodb_table.orders` — add `point_in_time_recovery { enabled = true }`.

**SQS `orders-dlq` (line 52) / `orders` (line 56)**
- CKV_AWS_27, encryption at rest: SQS already encrypts with SSE-SQS by default on new queues, so order payloads are covered; setting `sqs_managed_sse_enabled = true` would only make it explicit. No KMS key needed, and none is allowed here.

**DynamoDB `orders` (line 69)**
- CKV_AWS_28, point-in-time recovery: matters. This is the only durable copy of each order, and the consumer's `put_item` overwrites by `orderId` with no history. Enable PITR.
- CKV_AWS_119, customer-managed CMK: does not apply. The table is encrypted with an AWS-owned key by default, and a CMK is explicitly out of scope for this design.

**Log groups (lines 100, 105, 110)**
- CKV_AWS_158, KMS encryption: does not apply. Logs hold order IDs and request metadata, not secrets, and no KMS key is permitted.
- CKV_AWS_338, one-year retention: does not apply. The requirement is 14 days; the finding contradicts the stated design.

**Lambda `order-post` (line 243)**
- CKV_AWS_272, code signing: not applicable at this scale; no signing profile exists.
- CKV_AWS_116, Lambda DLQ: does not apply. This is a synchronous API invocation — failures return to API Gateway and the caller, and the message never reaches SQS if the send fails.
- CKV_AWS_173, env var encryption: does not apply; the only variable is a queue URL, and a CMK is excluded.
- CKV_AWS_115, reserved concurrency: not needed. ~1M requests/month is well under a request per second; a limit would only add throttling risk.
- CKV_AWS_117, VPC: explicitly excluded, and there is no VPC-only dependency (SQS is reached over the public endpoint).
- CKV_AWS_50, X-Ray: optional observability, not a correctness gap.

**Lambda `order-consumer` (line 266)**
- Same five as above, with one difference: CKV_AWS_116 does not apply because the SQS redrive policy with `maxReceiveCount = 3` into `orders-dlq` is already the DLQ mechanism for this function. Adding a Lambda DLQ on top would create a second, unused failure path.

**Lambda `order-get` (line 290)**
- Same five as `order-post`; read-only, synchronous, no queue involvement.

**API Gateway deployment (line 327)**
- CKV_AWS_237, create-before-destroy: already satisfied — the `lifecycle` block sets it. Nothing to change.

**API Gateway methods (lines 348, 365)**
- CKV_AWS_59, open access to back end: does not apply. A public web shop needs unauthenticated `POST /orders` and `GET /orders/{id}`; `authorization = "NONE"` is the intended design, and the back end is only reachable through the proxy integration.
- CKV2_AWS_53, request validation: would require a request model resource, and `handler_post.py` already rejects non-object and malformed JSON with a 400. Not worth adding for this.

**API Gateway stage (line 400)**
- CKV_AWS_76 / CKV2_AWS_4, access logging and log level: useful for a public endpoint but needs an account-level API Gateway CloudWatch role plus a log group — not a one-attribute change, and not required by the brief.
- CKV_AWS_120, caching: does not apply. At ~0.4 req/s, cache hits would be near zero and the hourly cache cost would dominate the bill.
- CKV_AWS_73, X-Ray: optional.
- CKV2_AWS_51, client certificate: does not apply; that is for mTLS to a non-Lambda back end.
- CKV2_AWS_29, WAF: not required here and adds fixed monthly cost; the handlers already validate input.

**S3 `order-receipts` (line 84)**
- CKV2_AWS_62, event notifications: does not apply; nothing consumes bucket events.
- CKV_AWS_21, versioning: low value — receipts are written once under `receipts/{orderId}.json` and never overwritten for a given order.
- CKV2_AWS_61, lifecycle: cost hygiene only, not a gap.
- CKV_AWS_18, access logging: needs a second bucket to receive logs; out of scope.
- CKV_AWS_144, cross-region replication: not required for a single-region shop.
- CKV_AWS_145, KMS default encryption: does not apply; SSE-S3 is the default and a CMK is excluded. Public access is already blocked, which is the part that matters.

One thing outside the findings: `bucket = "order-receipts"` is a globally unique name and will almost certainly collide on apply — consider a project/account suffix.