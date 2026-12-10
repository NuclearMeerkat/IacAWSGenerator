import os
import json
import boto3
from boto3.dynamodb.conditions import Key

DYNAMODB_TABLE = os.environ.get('DYNAMODB_TABLE')
dynamodb = boto3.resource('dynamodb')
table = dynamodb.Table(DYNAMODB_TABLE)


def lambda_handler(event, context):
    route = event.get('routeKey')
    if route == "GET /health":
        return {
            'statusCode': 200,
            'body': json.dumps({'status': 'ok'})
        }
    elif route == "POST /notes":
        try:
            body = json.loads(event.get('body', '{}'))
            note_id = body.get('noteId')
            if not note_id:
                return {'statusCode': 400, 'body': json.dumps({'error': 'noteId is required'})}

            # Save note to DynamoDB
            table.put_item(Item=body)

            return {'statusCode': 201, 'body': json.dumps({'message': 'Note saved'})}
        except Exception as e:
            return {'statusCode': 500, 'body': json.dumps({'error': str(e)})}
    else:
        return {'statusCode': 404, 'body': json.dumps({'error': 'Not found'})}

