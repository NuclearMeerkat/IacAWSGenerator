"""POST /photos - returns a presigned S3 PUT URL for the caller."""

import json
import os
import uuid
from datetime import datetime, timezone

import boto3

s3 = boto3.client("s3")
dynamodb = boto3.resource("dynamodb")

BUCKET = os.environ["UPLOAD_BUCKET"]
PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]
URL_EXPIRES_IN = int(os.environ.get("UPLOAD_URL_EXPIRES_IN", "300"))


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    sub = claims["sub"]

    photo_id = str(uuid.uuid4())
    key = f"uploads/{sub}/{photo_id}.jpg"
    created_at = datetime.now(timezone.utc).isoformat()

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": "image/jpeg"},
        ExpiresIn=URL_EXPIRES_IN,
    )

    dynamodb.Table(PHOTOS_TABLE).put_item(
        Item={
            "photo_id": photo_id,
            "gsi1pk": "PHOTO",
            "owner": sub,
            "s3_key": key,
            "created_at": created_at,
            "like_count": 0,
        }
    )

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(
            {
                "photoId": photo_id,
                "key": key,
                "uploadUrl": upload_url,
                "expiresIn": URL_EXPIRES_IN,
            }
        ),
    }
