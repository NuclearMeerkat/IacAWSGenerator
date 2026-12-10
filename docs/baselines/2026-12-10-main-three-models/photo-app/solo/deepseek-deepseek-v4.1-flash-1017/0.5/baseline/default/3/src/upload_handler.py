import json
import os
import uuid
from datetime import datetime, timezone

import boto3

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
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"error": "invalid JSON body"})

    user_id = body.get("user_id")
    content_type = body.get("content_type", "image/jpeg")
    if not user_id:
        return _response(400, {"error": "user_id is required"})

    photo_id = str(uuid.uuid4())
    key = "photos/{0}".format(photo_id)
    created_at = datetime.now(timezone.utc).isoformat()

    table.put_item(
        Item={
            "photo_id": photo_id,
            "user_id": user_id,
            "s3_key": key,
            "content_type": content_type,
            "created_at": created_at,
            "likes": 0,
        }
    )

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": PHOTOS_BUCKET, "Key": key, "ContentType": content_type},
        ExpiresIn=900,
    )

    return _response(201, {"photo_id": photo_id, "upload_url": upload_url})
