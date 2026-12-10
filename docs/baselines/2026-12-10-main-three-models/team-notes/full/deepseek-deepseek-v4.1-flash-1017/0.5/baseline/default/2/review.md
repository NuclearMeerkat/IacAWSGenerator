No `REVISE:` — this configuration has no standing charge that the request did not ask for. There is no fixed monthly charge for the HTTP API, Lambda function, on-demand DynamoDB table, IAM role/policy, or the empty CloudWatch log group; CloudWatch Logs only charges for ingested/stored logs, and the 7-day retention is requested. Usage-based charges are API Gateway HTTP API per request, Lambda per request plus duration/GB-second, DynamoDB on-demand read/write request units plus stored data, and CloudWatch Logs ingestion/storage. Exact monthly cost is an estimate without request volume, note size, Lambda memory, and duration; at internal-team load the biggest movers will usually be Lambda invocation/duration and API Gateway request count, with DynamoDB writes/storage rising if `POST /notes` volume or note payloads are large.

## DynamoDB `notes` (main.tf:27)

- **CKV_AWS_28 — PITR off.** Notes are the only copy of the team's content, and on-demand PITR is cheap at this volume; enabling it is worth it. Note it is a nested block (`point_in_time_recovery { enabled = true }`), not an attribute, so it is not a one-line attribute fix.
- **CKV_AWS_119 — CMK encryption.** Does not apply. DynamoDB is encrypted at rest with an AWS-owned key by default; a customer-managed key here would add key policy and cost for internal, non-regulated notes.

## CloudWatch log group (main.tf:43)

- **CKV_AWS_338 — 1-year retention.** Does not apply; the requirement is explicitly 7 days, and the config matches. Ignore this one.
- **CKV_AWS_158 — KMS encryption of logs.** Does not apply. The handler writes no note content to logs, and log data is already encrypted at rest with an AWS-owned key.

## Lambda `internal-notes-handler` (main.tf:111)

- **CKV_AWS_116 — DLQ.** Does not apply. API Gateway invokes this function synchronously; a dead-letter queue only covers async invocations.
- **CKV_AWS_173 — env var encryption.** Does not apply. The only variable is `TABLE_NAME`, which is not a secret. Do not add a KMS key for it.
- **CKV_AWS_117 — VPC.** Does not apply. There is no VPC in this design; the function reaches DynamoDB over the public AWS endpoint. Putting it in a VPC would mean subnets, a gateway endpoint, and more moving parts for no gain.
- **CKV_AWS_272 — code signing.** Not needed for an internal tool with a single deployer; it adds a signing profile and CI wiring.
- **CKV_AWS_115 — reserved concurrency.** Optional. A small cap would bound blast radius, but nothing in the design requires it.
- **CKV_AWS_50 — X-Ray.** Optional observability; not a gap for two routes.

## HTTP API routes (main.tf:150, main.tf:156)

- **CKV_AWS_309 — no authorization type.** This one matters. The `$default` stage with `auto_deploy` publishes the endpoint, and with no authorizer anyone who learns the URL can `POST /notes` and write to the table. `authorization_type` is a plain argument on `aws_apigatewayv2_route`, so this is a one-attribute fix per route. Callers then sign with SigV4 and need `execute-api:Invoke`; the Lambda handler's `routeKey` logic is unaffected.

## Stage (main.tf:162)

- **CKV_AWS_76 — access logging.** Low value here: the finding is aimed at REST APIs, and for HTTP APIs it needs an `access_log_settings` block plus a separate log group, not an attribute. Skip unless you later need per-request audit of who wrote which note.

REVISE: `aws_apigatewayv2_route.health` and `aws_apigatewayv2_route.notes` — set `authorization_type = "AWS_IAM"`.