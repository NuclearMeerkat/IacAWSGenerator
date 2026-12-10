"""Returns the reverse-chronological feed of uploaded photos."""

import base64
import json
import os
from decimal import Decimal

import boto3
from boto3.dynamodb.conditions import Key

TABLE_NAME = os.environ["TABLE_NAME"]
DEFAULT_LIMIT = 20
MAX_LIMIT = 50

table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def _encode_key(key):
    plain = {
        name: int(value) if isinstance(value, Decimal) else value
        for name, value in key.items()
    }
    return base64.urlsafe_b64encode(json.dumps(plain).encode()).decode()


def handler(event, context):
    params = event.get("queryStringParameters") or {}

    try:
        limit = int(params.get("limit", DEFAULT_LIMIT))
    except (TypeError, ValueError):
        return _response(400, {"message": "limit must be an integer"})
    limit = max(1, min(limit, MAX_LIMIT))

    query_kwargs = {
        "IndexName": "createdAt-index",
        "KeyConditionExpression": Key("feed").eq("PHOTO"),
        "ScanIndexForward": False,
        "Limit": limit,
    }

    token = params.get("nextToken")
    if token:
        try:
            query_kwargs["ExclusiveStartKey"] = json.loads(
                base64.urlsafe_b64decode(token.encode()).decode()
            )
        except (TypeError, ValueError):
            return _response(400, {"message": "invalid nextToken"})

    result = table.query(**query_kwargs)

    photos = [
        {
            "photoId": item.get("photoId"),
            "createdAt": int(item.get("createdAt", 0)),
            "contentType": item.get("contentType"),
            "s3Key": item.get("s3Key"),
            "likes": int(item.get("likes", 0)),
        }
        for item in result.get("Items", [])
    ]

    body = {"photos": photos}
    if result.get("LastEvaluatedKey"):
        body["nextToken"] = _encode_key(result["LastEvaluatedKey"])

    return _response(200, body)
