import json
import os
import boto3

dynamodb = boto3.resource('dynamodb')
table_name = os.environ['TABLE_NAME']

def handler(event, context):
    order_id = event['pathParameters']['id']
    table = dynamodb.Table(table_name)
    
    response = table.get_item(Key={'orderId': order_id})
    item = response.get('Item')
    
    if item:
        return {
            'statusCode': 200,
            'body': json.dumps(item)
        }
    else:
        return {
            'statusCode': 404,
            'body': json.dumps({'error': 'Order not found'})
        }
