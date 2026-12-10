import os
import json
import boto3

sqs = boto3.client('sqs')
queue_url = os.environ['SQS_QUEUE_URL']

def lambda_handler(event, context):
    try:
        order = json.loads(event['body'])
    except Exception:
        return {
            'statusCode': 400,
            'body': json.dumps({'message': 'Invalid JSON'})
        }
    
    # Send order to SQS queue
    sqs.send_message(QueueUrl=queue_url, MessageBody=json.dumps(order))

    return {
        'statusCode': 202,
        'body': json.dumps({'message': 'Order received'})
    }
