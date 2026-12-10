import json
import os
import uuid
from datetime import datetime, timezone

import boto3
from botocore.config import Config

s3 = boto3.client("s3", config=Config(signature_version="s3v4"))
photos = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])

BUCKET = os.environ["PHOTOS_BUCKET"]
CLOUDFRONT_DOMAIN = os.environ["CLOUDFRONT_DOMAIN"]


def response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body, default=str),
    }


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    body = json.loads(event.get("body") or "{}")
    content_type = body.get("contentType", "image/jpeg")

    photo_id = str(uuid.uuid4())
    key = f"photos/{user_id}/{photo_id}"

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": content_type},
        ExpiresIn=300,
    )

    photos.put_item(
        Item={
            "photoId": photo_id,
            "userId": user_id,
            "s3Key": key,
            "contentType": content_type,
            "status": "pending",
            "likeCount": 0,
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
    )

    return response(
        200,
        {
            "photoId": photo_id,
            "uploadUrl": upload_url,
            "imageUrl": f"https://{CLOUDFRONT_DOMAIN}/{key}",
        },
    )
