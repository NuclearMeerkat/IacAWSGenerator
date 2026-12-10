import json
import os
import uuid
from datetime import datetime, timezone

import boto3
from botocore.config import Config

s3 = boto3.client("s3", config=Config(signature_version="s3v4"))
dynamodb = boto3.resource("dynamodb")

BUCKET = os.environ["PHOTOS_BUCKET"]
PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]

ALLOWED_TYPES = {"image/jpeg", "image/png", "image/webp", "image/heic"}


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    body = json.loads(event.get("body") or "{}")
    content_type = body.get("content_type", "image/jpeg")
    if content_type not in ALLOWED_TYPES:
        return {
            "statusCode": 400,
            "headers": {"Content-Type": "application/json"},
            "body": json.dumps({"error": "unsupported content type"}),
        }

    photo_id = str(uuid.uuid4())
    key = f"photos/{user_id}/{photo_id}"

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": content_type},
        ExpiresIn=900,
    )

    dynamodb.Table(PHOTOS_TABLE).put_item(
        Item={
            "photo_id": photo_id,
            "user_id": user_id,
            "s3_key": key,
            "content_type": content_type,
            "likes_count": 0,
            "created_at": datetime.now(timezone.utc).isoformat(),
        }
    )

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photo_id": photo_id, "upload_url": upload_url}),
    }
