import json
import os
import time
import uuid

import boto3
from botocore.config import Config

s3 = boto3.client('s3', config=Config(signature_version='s3v4'))
dynamodb = boto3.resource('dynamodb')

PHOTOS_TABLE = os.environ['PHOTOS_TABLE']
PHOTO_BUCKET = os.environ['PHOTO_BUCKET']
URL_EXPIRES = int(os.environ.get('UPLOAD_URL_EXPIRES_SECONDS', '300'))


def _response(status, body):
    return {
        'statusCode': status,
        'headers': {'Content-Type': 'application/json'},
        'body': json.dumps(body),
    }


def handler(event, context):
    claims = event['requestContext']['authorizer']['jwt']['claims']
    user_id = claims['sub']

    try:
        body = json.loads(event.get('body') or '{}')
    except json.JSONDecodeError:
        return _response(400, {'message': 'Request body must be valid JSON'})

    content_type = body.get('contentType') or 'image/jpeg'
    photo_id = str(uuid.uuid4())
    s3_key = 'photos/{0}/{1}'.format(user_id, photo_id)

    upload_url = s3.generate_presigned_url(
        'put_object',
        Params={
            'Bucket': PHOTO_BUCKET,
            'Key': s3_key,
            'ContentType': content_type,
        },
        ExpiresIn=URL_EXPIRES,
    )

    dynamodb.Table(PHOTOS_TABLE).put_item(
        Item={
            'photoId': photo_id,
            'userId': user_id,
            's3Key': s3_key,
            'contentType': content_type,
            'createdAt': int(time.time()),
        }
    )

    return _response(200, {
        'photoId': photo_id,
        's3Key': s3_key,
        'uploadUrl': upload_url,
        'expiresIn': URL_EXPIRES,
    })
