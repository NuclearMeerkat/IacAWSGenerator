import json
import boto3
import os

dynamodb = boto3.client('dynamodb')
TABLE_NAME = 'orders'

def handler(event, context):
    order_id = event.get('pathParameters', {}).get('id')
    if not order_id:
        return {'statusCode': 400, 'body': 'Missing id'}
        
    response = dynamodb.get_item(
        TableName=TABLE_NAME,
        Key={'orderId': {'S': order_id}}
    )
    
    item = response.get('Item')
    if not item:
        return {'statusCode': 404, 'body': 'Not found'}
        
    return {
        'statusCode': 200,
        'body': json.dumps({'orderId': item['orderId']['S']})
    }
