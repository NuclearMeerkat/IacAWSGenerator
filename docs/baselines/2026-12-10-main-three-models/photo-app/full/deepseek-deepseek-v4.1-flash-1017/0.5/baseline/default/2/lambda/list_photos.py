import base64
import json
import os

import boto3
from boto3.dynamodb.conditions import Attr

REGION = os.environ.get("AWS_REGION", "us-east-1")
TABLE = os.environ["TABLE_NAME"]
CDN_DOMAIN = os.environ["CDN_DOMAIN"]
DEFAULT_LIMIT = 20
MAX_LIMIT = 50

ddb = boto3.resource("dynamodb", region_name=REGION)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {
            "Content-Type": "application/json",
            "Access-Control-Allow-Origin": "*",
        },
        "body": json.dumps(payload),
    }


def _encode_key(key):
    return base64.urlsafe_b64encode(json.dumps(key).encode("utf-8")).decode("utf-8")


def _decode_key(token):
    return json.loads(base64.urlsafe_b64decode(token.encode("utf-8")).decode("utf-8"))


def handler(event, context):
    params = event.get("queryStringParameters") or {}

    try:
        limit = int(params.get("limit", DEFAULT_LIMIT))
    except (TypeError, ValueError):
        return _response(400, {"message": "limit must be an integer"})
    limit = max(1, min(limit, MAX_LIMIT))

    scan_kwargs = {
        "FilterExpression": Attr("sk").eq("META"),
        "Limit": limit,
    }

    next_token = params.get("nextToken")
    if next_token:
        try:
            scan_kwargs["ExclusiveStartKey"] = _decode_key(next_token)
        except (ValueError, TypeError):
            return _response(400, {"message": "invalid nextToken"})

    result = ddb.Table(TABLE).scan(**scan_kwargs)

    items = []
    for item in result.get("Items", []):
        s3_key = item.get("s3Key", "")
        items.append(
            {
                "photoId": item.get("photoId"),
                "userId": item.get("userId"),
                "createdAt": int(item.get("createdAt", 0)),
                "likeCount": int(item.get("likeCount", 0)),
                "photoUrl": "https://{}/{}".format(CDN_DOMAIN, s3_key),
            }
        )

    items.sort(key=lambda entry: entry["createdAt"], reverse=True)

    payload = {"items": items}
    last_key = result.get("LastEvaluatedKey")
    if last_key:
        payload["nextToken"] = _encode_key(last_key)

    return _response(200, payload)
