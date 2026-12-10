import json
import boto3
import os

sqs = boto3.client('sqs')
QUEUE_URL = os.environ.get('QUEUE_URL', 'orders')

def handler(event, context):
    body = event.get('body', '{}')
    # In a real app, we would resolve the queue URL properly
    # sqs.send_message(QueueUrl=QUEUE_URL, MessageBody=body)
    return {
        'statusCode': 202,
        'body': json.dumps({'message': 'Order accepted'})
    }
