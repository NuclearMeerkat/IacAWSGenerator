## 7a030b30-ce1b-4744-aca9-6294ad6f49f8

- HTTP API is deployed with a $default stage (auto_deploy) so the routes are reachable; no custom domain or CORS config is added.
- Lambda function name is notes-handler, runtime python3.12, handler handler.handler, packaged from handler.py via archive_file.
- DynamoDB table 'notes' uses PAY_PER_REQUEST billing with hash key noteId (string); no GSIs, streams, or PITR.
- Lambda IAM is a custom least-privilege policy: dynamodb:GetItem and dynamodb:PutItem on the notes table ARN, plus logs:CreateLogStream and logs:PutLogEvents scoped to the function's own log group.
- Log retention of 7 days is applied via a Terraform-managed CloudWatch log group at /aws/lambda/notes-handler.
- Project tag is set in the provider default_tags; Name tags are only added to resources that accept tags.

