import base64
import json
import os

import boto3
from boto3.dynamodb.conditions import Key

TABLE_NAME = os.environ["TABLE_NAME"]
CLOUDFRONT_DOMAIN = os.environ["CLOUDFRONT_DOMAIN"].rstrip("/")
DEFAULT_LIMIT = 20
MAX_LIMIT = 50

table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    params = event.get("queryStringParameters") or {}

    try:
        limit = int(params.get("limit", DEFAULT_LIMIT))
    except (TypeError, ValueError):
        return _response(400, {"error": "limit must be an integer"})
    limit = max(1, min(limit, MAX_LIMIT))

    query_kwargs = {
        "IndexName": "photos-by-created",
        "KeyConditionExpression": Key("gsi1pk").eq("PHOTO"),
        "ScanIndexForward": False,
        "Limit": limit,
    }

    cursor = params.get("cursor")
    if cursor:
        try:
            query_kwargs["ExclusiveStartKey"] = json.loads(
                base64.b64decode(cursor).decode("utf-8")
            )
        except (ValueError, UnicodeDecodeError):
            return _response(400, {"error": "invalid cursor"})

    result = table.query(**query_kwargs)

    photos = [
        {
            "photoId": item["photoId"],
            "userId": item["userId"],
            "createdAt": item["createdAt"],
            "likeCount": int(item.get("likeCount", 0)),
            "imageUrl": f"https://{CLOUDFRONT_DOMAIN}/{item['key']}",
        }
        for item in result.get("Items", [])
    ]

    next_cursor = None
    if result.get("LastEvaluatedKey"):
        next_cursor = base64.b64encode(
            json.dumps(result["LastEvaluatedKey"]).encode("utf-8")
        ).decode("utf-8")

    return _response(200, {"photos": photos, "nextCursor": next_cursor})
