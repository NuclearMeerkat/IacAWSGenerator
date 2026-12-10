import json
import os
import boto3
import uuid

DYNAMODB_TABLE_NAME = os.environ['DYNAMODB_TABLE_NAME']

client = boto3.client('dynamodb')


def lambda_handler(event, context):
    route_key = event.get('routeKey')

    if route_key == 'GET /health':
        return {
            'statusCode': 200,
            'headers': {'Content-Type': 'application/json'},
            'body': json.dumps({'status': 'ok'})
        }

    elif route_key == 'POST /notes':
        try:
            body = json.loads(event.get('body', '{}'))
            note_content = body.get('note')
            if not note_content:
                return {
                    'statusCode': 400,
                    'body': json.dumps({'error': 'Missing note content'})
                }

            note_id = str(uuid.uuid4())
            client.put_item(
                TableName=DYNAMODB_TABLE_NAME,
                Item={
                    'noteId': {'S': note_id},
                    'note': {'S': note_content}
                }
            )

            return {
                'statusCode': 201,
                'headers': {'Content-Type': 'application/json'},
                'body': json.dumps({'noteId': note_id})
            }

        except Exception as e:
            return {
                'statusCode': 500,
                'body': json.dumps({'error': str(e)})
            }

    else:
        return {
            'statusCode': 404,
            'body': json.dumps({'error': 'Route not found'})
        }
