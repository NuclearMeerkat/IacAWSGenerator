## dc2220d9-4958-4e73-ba58-c906fd28038b

- Using AWS Lambda with Python 3.12 runtime supports both GET and POST methods on the same HTTP API.
- DynamoDB table 'notes' will have a primary key 'noteId' as a hash key only.
- Lambda execution role will have permissions limited to read/write the 'notes' table only.
- Lambda logs retention is set to 7 days as requested.
- API Gateway HTTP API will have two routes: GET /health and POST /notes.
- The usage load is small as this is an internal tool.

