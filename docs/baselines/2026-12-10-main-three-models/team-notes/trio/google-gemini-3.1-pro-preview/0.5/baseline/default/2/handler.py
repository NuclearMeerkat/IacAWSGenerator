import json
import os
import boto3
import uuid

dynamodb = boto3.resource('dynamodb')
table_name = os.environ.get('TABLE_NAME', 'notes')
table = dynamodb.Table(table_name)

def lambda_handler(event, context):
    route_key = event.get('routeKey', '')
    
    if route_key == 'GET /health':
        return {
            'statusCode': 200,
            'body': json.dumps({'status': 'ok'})
        }
    elif route_key == 'POST /notes':
        try:
            body = json.loads(event.get('body', '{}'))
            note_id = str(uuid.uuid4())
            item = {
                'noteId': note_id,
                'content': body.get('content', '')
            }
            table.put_item(Item=item)
            return {
                'statusCode': 201,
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
            'body': json.dumps({'error': 'Not Found'})
        }
