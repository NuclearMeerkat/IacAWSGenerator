## 0b768cd4-4192-48a8-a213-ba0b4511770d

- The backend requires storage for user-uploaded photos, user management, and a scalable API for browsing and liking photos.
- A public facing API needs to handle moderate load (small usage tier).
- Simple authentication via AWS Cognito user pools to manage users and access.
- Data persistence for photo metadata and likes will be handled with DynamoDB for scalability and low latency.
- Photos themselves will be stored in S3 with public read access for browsing.
- An API Gateway will expose REST endpoints integrated with Lambda functions for business logic.

