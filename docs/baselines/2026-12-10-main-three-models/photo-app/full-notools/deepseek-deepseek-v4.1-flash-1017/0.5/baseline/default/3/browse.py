import json
import os

import boto3

dynamodb = boto3.resource('dynamodb')

PHOTOS_TABLE = os.environ['PHOTOS_TABLE']
CLOUDFRONT_DOMAIN = os.environ['CLOUDFRONT_DOMAIN']
MAX_ITEMS = int(os.environ.get('MAX_ITEMS', '50'))


def _response(status, body):
    return {
        'statusCode': status,
        'headers': {'Content-Type': 'application/json'},
        'body': json.dumps(body),
    }


def handler(event, context):
    table = dynamodb.Table(PHOTOS_TABLE)

    items = []
    scan_kwargs = {'Limit': MAX_ITEMS}
    while True:
        result = table.scan(**scan_kwargs)
        items.extend(result.get('Items', []))
        last_key = result.get('LastEvaluatedKey')
        if not last_key or len(items) >= MAX_ITEMS:
            break
        scan_kwargs['ExclusiveStartKey'] = last_key

    items = items[:MAX_ITEMS]
    items.sort(key=lambda item: int(item.get('createdAt', 0)), reverse=True)

    photos = [
        {
            'photoId': item.get('photoId'),
            'userId': item.get('userId'),
            'contentType': item.get('contentType'),
            'createdAt': int(item.get('createdAt', 0)),
            'imageUrl': 'https://{0}/{1}'.format(CLOUDFRONT_DOMAIN, item.get('s3Key', '')),
        }
        for item in items
    ]

    return _response(200, {'photos': photos, 'count': len(photos)})
