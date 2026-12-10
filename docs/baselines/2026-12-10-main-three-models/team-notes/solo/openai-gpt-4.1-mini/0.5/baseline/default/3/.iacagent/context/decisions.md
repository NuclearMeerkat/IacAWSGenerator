## 25262f70-70f2-4f41-861e-9c76ab40f5a7

- The Lambda function handler file is named handler.py.
- The DynamoDB table uses PAY_PER_REQUEST billing mode as requested.
- The Lambda function uses Python 3.12 runtime.
- The Lambda function has a single IAM role with least privilege allowing only read/write to the notes table.
- The HTTP API routes both /health GET and /notes POST to the same Lambda function integration.
- The Lambda logs retention is set to 7 days as requested.
- AWS provider is pinned to >= 5.0.0 and region is eu-central-1.
- Tags include Project set in provider default_tags and Name on resources that accept tags.

