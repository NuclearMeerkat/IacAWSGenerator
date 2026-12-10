import json
import os
import boto3
import uuid

dynamodb = boto3.resource('dynamodb')
table = dynamodb.Table(os.environ['NOTES_TABLE'])

def lambda_handler(event, context):
    route_key = event.get('requestContext', {}).get('http', {}).get('method') + ' ' + event.get('requestContext', {}).get('http', {}).get('path')

    if route_key == 'GET /health':
        return {
            'statusCode': 200,
            'headers': {'Content-Type': 'application/json'},
            'body': json.dumps({'status': 'ok'})
        }

    elif route_key == 'POST /notes':
        try:
            body = json.loads(event.get('body', '{}'))
            note_id = str(uuid.uuid4())
            item = {'noteId': note_id, 'note': body.get('note', '')}
            table.put_item(Item=item)
            return {
                'statusCode': 201,
                'headers': {'Content-Type': 'application/json'},
                'body': json.dumps({'noteId': note_id})
            }
        except Exception as e:
            return {
                'statusCode': 400,
                'headers': {'Content-Type': 'application/json'},
                'body': json.dumps({'error': str(e)})
            }

    else:
        return {
            'statusCode': 404,
            'headers': {'Content-Type': 'application/json'},
            'body': json.dumps({'error': 'Not found'})
        }
