## 4e471c35-008f-44f1-87e1-aebdb1c2de28

- Load is internal: about 10k requests and 1 GB per month, matching an internal team tool.
- HTTP API (API Gateway v2) with a $default stage that auto-deploys, and Lambda proxy integration using payload format 2.0 for both routes.
- The Lambda generates noteId itself (UUID) on POST /notes, since noteId is the hash key and the request does not supply it; GET /health returns a static 200 response.
- Lambda execution role is scoped to only dynamodb:GetItem and dynamodb:PutItem on the notes table ARN, with no other permissions.
- A CloudWatch log group for the Lambda is created explicitly with 7-day retention so the retention is managed by Terraform rather than left at never-expire.
- No VPC, KMS key, NAT gateway, or code signing, since the request does not ask for them.
- Lambda handler source is included so the deployment package can be built; application logic is not checked by this tool.
- The validate failure is a packaging problem, not a plan problem: the configuration must be emitted as .tf files at the top level of the project, starting with main.tf, alongside handler.py. The requirements are unchanged.

