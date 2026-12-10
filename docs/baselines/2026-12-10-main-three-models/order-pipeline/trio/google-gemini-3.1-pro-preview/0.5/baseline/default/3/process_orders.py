import json
import os
import boto3

dynamodb = boto3.client('dynamodb')
s3 = boto3.client('s3')
table_name = os.environ['TABLE_NAME']
bucket_name = os.environ['BUCKET_NAME']

def handler(event, context):
    for record in event['Records']:
        body = json.loads(record['body'])
        order_id = body.get('orderId', 'unknown')
        
        dynamodb.put_item(
            TableName=table_name,
            Item={'orderId': {'S': order_id}, 'data': {'S': json.dumps(body)}}
        )
        
        s3.put_object(
            Bucket=bucket_name,
            Key=f'{order_id}.json',
            Body=json.dumps(body)
        )
