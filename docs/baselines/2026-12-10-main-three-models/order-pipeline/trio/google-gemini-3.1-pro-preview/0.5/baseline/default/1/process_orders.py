import json
import os
import boto3

dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')

table_name = os.environ['TABLE_NAME']
bucket_name = os.environ['BUCKET_NAME']

def handler(event, context):
    table = dynamodb.Table(table_name)
    
    for record in event['Records']:
        body = json.loads(record['body'])
        order_id = body['orderId']
        
        table.put_item(Item=body)
        
        s3.put_object(
            Bucket=bucket_name,
            Key=f"{order_id}.json",
            Body=json.dumps(body)
        )
