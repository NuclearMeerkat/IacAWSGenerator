## fc2f2d45-dda0-4ac9-a229-ca72edeeca80

- The backend will use AWS Lambda for serverless compute to handle API requests.
- API Gateway will be used to expose REST APIs for mobile app interaction.
- DynamoDB will be used for storing metadata about photos and likes due to its scalability and low latency.
- S3 will be used for storing the photo uploads as durable object storage.
- Cognito will be used for user authentication and management to secure the app.
- The region will be us-east-1 as a common default for broad AWS service availability.
- The usage is small, assuming about 1 million requests and 50 GB data per month.

