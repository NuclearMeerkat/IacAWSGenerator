I read the configuration: it matches the requested HTTP API, single Python 3.12 Lambda, on-demand `notes` table, least-privilege table policy, and 7-day log retention. No configured resource carries a standing monthly charge: the HTTP API, Lambda, DynamoDB on-demand table, IAM role/policies, and log group have no idle fee; CloudWatch Logs charges only for ingested/stored log data, and the 7-day retention bounds that storage. Costs are usage-based: API Gateway HTTP API per request, Lambda per invocation and GB-second, DynamoDB per read/write request plus stored data, and CloudWatch Logs ingestion/storage; IAM is free. At the stated internal load, the biggest movers are likely API Gateway request charges and Lambda invocations/duration, with DynamoDB writes from `POST /notes` next; `GET /health` is cheap, and log storage matters mainly if logging is verbose. All figures here are estimates because no cost tool or price check was provided.

REVISE: `aws_dynamodb_table.notes` — enable `point_in_time_recovery` (`point_in_time_recovery { enabled = true }`).

**aws_dynamodb_table.notes (main.tf:32)**
- CKV_AWS_28 (PITR): Matters. This is the only durable store for the notes; a bad write or delete has no recovery path today. Enable PITR — cheap on on-demand and the one change worth making.
- CKV_AWS_119 (KMS CMK): Does not apply. The table holds internal notes, not regulated data; default AWS-owned encryption at rest is adequate. A CMK adds key-management overhead for no real gain here.

**aws_cloudwatch_log_group.lambda (main.tf:108)**
- CKV_AWS_158 (KMS log encryption): Does not apply. These are ordinary Lambda execution logs; default encryption is fine.
- CKV_AWS_338 (≥1 year retention): Does not apply. The requirement explicitly asks for 7 days; keep `retention_in_days = 7` and disregard this check.

**aws_lambda_function.handler (main.tf:117)**
- CKV_AWS_272 (code signing): Does not apply. Internal tool, single trusted artifact; signing adds pipeline overhead without a threat to address.
- CKV_AWS_116 (DLQ): Does not apply. The function is invoked synchronously by API Gateway, not via async/event sources, so a DLQ has nothing to catch.
- CKV_AWS_173 (env var KMS): Does not apply. The only env var is `NOTES_TABLE` (a table name), no secret to protect.
- CKV_AWS_115 (reserved concurrency): Optional. Not needed for an internal tool; skip unless you later see runaway invocations.
- CKV_AWS_117 (VPC): Does not apply. The function talks to DynamoDB over the public endpoint; putting it in a VPC would add NAT/endpoint cost for no benefit.
- CKV_AWS_50 (X-Ray): Optional observability. Nice-to-have, not required by the design.

**aws_apigatewayv2_route.health / .notes (main.tf:159, 165)**
- CKV_AWS_309 (authorization type): Worth noting. Both routes are unauthenticated, so anyone with the URL can POST notes. That is a real exposure for an "internal" tool, but the remedy is an authorizer (JWT/IAM), not a single attribute flip — flag it for the team rather than silencing the check.

**aws_apigatewayv2_stage.default (main.tf:171)**
- CKV_AWS_76 (access logging): Optional. Useful for audit but requires a log group plus `access_log_settings`; not an attribute-only change, so leave it unless audit requirements appear.

Net: only the PITR finding both matters and is a clean one-attribute fix; the rest are either out of scope for an internal tool or conflict with the stated requirements.