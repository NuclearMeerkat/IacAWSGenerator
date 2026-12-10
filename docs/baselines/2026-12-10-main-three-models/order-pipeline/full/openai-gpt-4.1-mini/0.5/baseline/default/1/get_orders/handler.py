import os
import json
import boto3
from boto3.dynamodb.conditions import Key

dynamodb = boto3.resource('dynamodb')
table_name = os.environ['DYNAMODB_TABLE']
table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    order_id = event['pathParameters']['id']

    try:
        response = table.get_item(Key={'orderId': order_id})
        item = response.get('Item')
        if not item:
            return {
                'statusCode': 404,
                'body': json.dumps({'message': 'Order not found'})
            }
        return {
            'statusCode': 200,
            'body': json.dumps(item)
        }
    except Exception:
        return {
            'statusCode': 500,
            'body': json.dumps({'message': 'Internal server error'})
        }
