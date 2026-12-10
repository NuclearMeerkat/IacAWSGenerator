import json
import boto3
import os

dynamodb = boto3.client('dynamodb')
s3 = boto3.client('s3')

TABLE_NAME = 'orders'
BUCKET_NAME = 'order-receipts'

def handler(event, context):
    for record in event.get('Records', []):
        payload = json.loads(record['body'])
        order_id = payload.get('orderId', 'unknown')
        
        dynamodb.put_item(
            TableName=TABLE_NAME,
            Item={'orderId': {'S': order_id}}
        )
        
        s3.put_object(
            Bucket=BUCKET_NAME,
            Key=f"{order_id}.json",
            Body=json.dumps(payload)
        )
    return {'statusCode': 200}
