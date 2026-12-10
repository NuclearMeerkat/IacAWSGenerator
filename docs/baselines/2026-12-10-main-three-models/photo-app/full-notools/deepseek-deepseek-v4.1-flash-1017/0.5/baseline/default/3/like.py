import json
import os
import time

import boto3

dynamodb = boto3.resource('dynamodb')

LIKES_TABLE = os.environ['LIKES_TABLE']


def _response(status, body):
    return {
        'statusCode': status,
        'headers': {'Content-Type': 'application/json'},
        'body': json.dumps(body),
    }


def handler(event, context):
    claims = event['requestContext']['authorizer']['jwt']['claims']
    user_id = claims['sub']

    path_params = event.get('pathParameters') or {}
    photo_id = path_params.get('photoId')
    if not photo_id:
        return _response(400, {'message': 'photoId is required'})

    method = event['requestContext']['http']['method']
    table = dynamodb.Table(LIKES_TABLE)

    if method == 'DELETE':
        table.delete_item(Key={'photoId': photo_id, 'userId': user_id})
        return _response(200, {'photoId': photo_id, 'liked': False})

    table.put_item(
        Item={
            'photoId': photo_id,
            'userId': user_id,
            'likedAt': int(time.time()),
        }
    )
    return _response(200, {'photoId': photo_id, 'liked': True})
