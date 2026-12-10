import json
import os
import boto3
import uuid

sqs = boto3.client('sqs')
queue_url = os.environ['QUEUE_URL']

def handler(event, context):
    order_id = str(uuid.uuid4())
    body = json.loads(event.get('body', '{}'))
    body['orderId'] = order_id
    
    sqs.send_message(
        QueueUrl=queue_url,
        MessageBody=json.dumps(body)
    )
    
    return {
        'statusCode': 201,
        'body': json.dumps({'orderId': order_id})
    }
