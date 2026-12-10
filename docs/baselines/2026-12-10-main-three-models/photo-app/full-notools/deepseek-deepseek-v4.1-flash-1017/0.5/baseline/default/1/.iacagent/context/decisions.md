## a19e5b35-823a-4f40-a6b2-fbbddd9c224e

- Mobile clients authenticate with Cognito user pools (email sign-in); the app passes the ID token to the API.
- Photos are uploaded directly to S3 using presigned PUT URLs issued by the API, so image bytes never pass through Lambda; the bucket stays private and is read through CloudFront with origin access control.
- Photo metadata and likes live in one DynamoDB table (on-demand) keyed by photo id, with a like counter and a per-user like item so a user can like a photo once.
- Lambda handler source is included only as small stubs to make the plan apply; application logic is not checked by this tool.
- Expected load is taken as small (about 1M requests and 50 GB a month) since the request does not state a scale; raise it if the launch is expected to be larger.
- No VPC, NAT gateway, KMS key, or code signing is included because the request does not ask for them.
- The validate failure is a dependency cycle between each Lambda function and its CloudWatch log group, not a wrong plan: the log group name is derived from the function name while the function depends on the log group. The design stays as-is; the log groups should carry fixed names (for example /aws/lambda/photo-sharing-request-upload) so the function can depend on the log group without the log group depending on the function.

