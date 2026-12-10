import json
import os

import boto3
from boto3.dynamodb.conditions import Key

s3 = boto3.client("s3")
dynamodb = boto3.resource("dynamodb")

PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]
PHOTOS_BUCKET = os.environ["PHOTOS_BUCKET"]

table = dynamodb.Table(PHOTOS_TABLE)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    params = event.get("queryStringParameters") or {}
    try:
        limit = int(params.get("limit", 20))
    except (TypeError, ValueError):
        return _response(400, {"error": "limit must be an integer"})
    limit = max(1, min(limit, 100))

    result = table.query(
        IndexName="created_at_index",
        KeyConditionExpression=Key("created_at").gte(""),
        ScanIndexForward=False,
        Limit=limit,
    )

    photos = []
    for item in result.get("Items", []):
        url = s3.generate_presigned_url(
            "get_object",
            Params={"Bucket": PHOTOS_BUCKET, "Key": item["s3_key"]},
            ExpiresIn=900,
        )
        photos.append(
            {
                "photo_id": item["photo_id"],
                "user_id": item["user_id"],
                "created_at": item["created_at"],
                "likes": int(item.get("likes", 0)),
                "url": url,
            }
        )

    return _response(200, {"photos": photos})
