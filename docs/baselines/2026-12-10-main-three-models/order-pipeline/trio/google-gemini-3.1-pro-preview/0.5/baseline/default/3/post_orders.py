import json
import os
import boto3

sqs = boto3.client('sqs')
queue_url = os.environ['QUEUE_URL']

def handler(event, context):
    body = event.get('body', '{}')
    sqs.send_message(QueueUrl=queue_url, MessageBody=body)
    return {
        'statusCode': 202,
        'body': json.dumps({'message': 'Order accepted'})
    }
