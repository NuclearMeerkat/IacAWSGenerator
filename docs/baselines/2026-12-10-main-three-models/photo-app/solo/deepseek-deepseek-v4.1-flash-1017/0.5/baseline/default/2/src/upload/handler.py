import json
import os
import time
import uuid

import boto3
from botocore.config import Config

s3 = boto3.client("s3", config=Config(signature_version="s3v4"))
table = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])
BUCKET = os.environ["PHOTOS_BUCKET"]


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    body = json.loads(event.get("body") or "{}")
    user_id = body.get("userId")
    if not user_id:
        return _response(400, {"error": "userId is required"})

    photo_id = str(uuid.uuid4())
    key = "photos/{}.jpg".format(photo_id)

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": "image/jpeg"},
        ExpiresIn=900,
    )

    table.put_item(
        Item={
            "photoId": photo_id,
            "userId": user_id,
            "s3Key": key,
            "caption": body.get("caption", ""),
            "likeCount": 0,
            "createdAt": int(time.time()),
        }
    )

    return _response(
        200,
        {"photoId": photo_id, "uploadUrl": upload_url, "s3Key": key},
    )
