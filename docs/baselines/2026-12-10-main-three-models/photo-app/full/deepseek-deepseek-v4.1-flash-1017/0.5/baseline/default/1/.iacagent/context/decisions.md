## 186df8d2-0712-4ff7-a83d-3ce8cddbf7a7

- Backend only; the mobile app itself is not built here.
- Load is unstated, so sized for a small launch: about 1 million requests and 50 GB a month.
- Uploads go directly to S3 via presigned URLs so photo bytes never pass through Lambda.
- Photo metadata and likes live in one DynamoDB table with a composite key (photo id plus sort key) and a like counter.
- Authentication is a Cognito user pool; the API accepts the Cognito JWT.
- Images are served through CloudFront in front of the S3 bucket; the bucket stays private.
- One region for everything; no VPC, KMS key, or custom domain unless asked later.
- Application logic in the handlers is minimal and is not checked by this tool.
- The plan is unchanged by this review: the single validate failure is a provider-version mismatch in iam.tf, not a wrong design. The AWS provider is pinned to ~> 5.0, where the aws_region data source exposes the region as `name`; the `region` attribute only exists from provider 6.x. Either read data.aws_region.current.name or pin the provider to ~> 6.0 and keep `region`.

