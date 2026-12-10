import datetime
import json
import os
import uuid

import boto3
from botocore.config import Config

BUCKET_NAME = os.environ["BUCKET_NAME"]
TABLE_NAME = os.environ["TABLE_NAME"]
UPLOAD_EXPIRES_SECONDS = int(os.environ.get("UPLOAD_EXPIRES_SECONDS", "300"))

s3 = boto3.client("s3", config=Config(signature_version="s3v4"))
table = boto3.resource("dynamodb").Table(TABLE_NAME)

CONTENT_TYPE_EXTENSIONS = {
    "image/jpeg": "jpg",
    "image/png": "png",
    "image/webp": "webp",
    "image/heic": "heic",
}


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"error": "request body must be valid JSON"})

    content_type = body.get("contentType", "image/jpeg")
    if content_type not in CONTENT_TYPE_EXTENSIONS:
        return _response(400, {"error": "unsupported contentType"})

    photo_id = str(uuid.uuid4())
    key = f"photos/{user_id}/{photo_id}.{CONTENT_TYPE_EXTENSIONS[content_type]}"
    created_at = datetime.datetime.now(datetime.timezone.utc).isoformat()

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET_NAME, "Key": key, "ContentType": content_type},
        ExpiresIn=UPLOAD_EXPIRES_SECONDS,
    )

    table.put_item(
        Item={
            "pk": f"PHOTO#{photo_id}",
            "sk": "META",
            "photoId": photo_id,
            "userId": user_id,
            "key": key,
            "contentType": content_type,
            "createdAt": created_at,
            "likeCount": 0,
            "gsi1pk": "PHOTO",
            "gsi1sk": created_at,
        }
    )

    return _response(
        201,
        {
            "photoId": photo_id,
            "key": key,
            "uploadUrl": upload_url,
            "expiresIn": UPLOAD_EXPIRES_SECONDS,
        },
    )
