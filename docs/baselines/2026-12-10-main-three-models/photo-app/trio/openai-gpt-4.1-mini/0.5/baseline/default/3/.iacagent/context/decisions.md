## b348c1b9-7ec3-449e-bcec-36f87a8ddf4d

- Use us-east-1 as the AWS region for lowest latency and broadest service availability.
- Use 'small' usage tier as default for expected load.
- Photos will be stored in S3 for scalability and durability.
- A DynamoDB table will be used to store metadata about photos and likes for low latency and scalability.
- An API Gateway will front Lambda functions to handle backend logic for uploading, browsing, and liking photos.
- Use Cognito User Pool for user authentication to secure the app backend.

