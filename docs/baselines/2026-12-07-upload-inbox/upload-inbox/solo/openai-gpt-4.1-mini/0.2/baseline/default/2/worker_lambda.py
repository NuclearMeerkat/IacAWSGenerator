import json
import boto3
import os
import uuid

sqs = boto3.client('sqs')
dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')

queue_url = None

table_name = os.environ.get('UPLOADS_TABLE_NAME')
bucket_name = os.environ.get('UPLOADS_BUCKET_NAME')
table = None


def handler(event, context):
    global queue_url, table
    if queue_url is None:
        queue_url = os.environ.get('UPLOADS_QUEUE_URL')
    if table is None:
        table = dynamodb.Table(table_name)

    for record in event.get('Records', []):
        body = record.get('body')
        try:
            upload = json.loads(body)
            upload_id = str(uuid.uuid4())
            file_name = upload['fileName']
            content_type = upload['contentType']

            # Store in DynamoDB
            item = {
                'id': upload_id,
                'fileName': file_name,
                'contentType': content_type,
                'status': 'stored'
            }
            table.put_item(Item=item)

            # Write manifest to S3
            manifest = json.dumps(item)
            s3.put_object(Bucket=bucket_name, Key=f"{upload_id}.json", Body=manifest, ContentType='application/json')

        except Exception as e:
            print(f"Error processing record: {e}")
