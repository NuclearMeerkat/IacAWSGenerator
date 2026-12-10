import os
import json
import boto3
from botocore.exceptions import ClientError

dynamodb = boto3.resource('dynamodb')
s3 = boto3.client('s3')

table_name = os.environ['DYNAMODB_TABLE']
bucket_name = os.environ['S3_BUCKET']
table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    for record in event['Records']:
        try:
            order = json.loads(record['body'])
            order_id = order['orderId']

            # Write order to DynamoDB
            table.put_item(Item=order)

            # Store JSON receipt in S3
            receipt_key = f"receipts/{order_id}.json"
            s3.put_object(Bucket=bucket_name, Key=receipt_key, Body=json.dumps(order), ContentType='application/json')

        except (KeyError, ClientError, json.JSONDecodeError) as e:
            # Let Lambda retry by raising error
            raise e

    return {'statusCode': 200}
