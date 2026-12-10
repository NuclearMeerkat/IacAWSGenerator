import json
import os
import boto3

dynamodb = boto3.client('dynamodb')
table_name = os.environ['TABLE_NAME']

def handler(event, context):
    order_id = event['pathParameters']['id']
    response = dynamodb.get_item(
        TableName=table_name,
        Key={'orderId': {'S': order_id}}
    )
    
    item = response.get('Item')
    if not item:
        return {'statusCode': 404, 'body': json.dumps({'error': 'Not found'})}
        
    return {
        'statusCode': 200,
        'body': item['data']['S']
    }
