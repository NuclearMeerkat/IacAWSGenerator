"""Issues presigned S3 PUT URLs so the mobile app uploads photos directly."""

import json
import os
import time
import uuid

import boto3
from botocore.config import Config

BUCKET = os.environ["PHOTO_BUCKET"]
TABLE_NAME = os.environ["TABLE_NAME"]
URL_EXPIRY_SECONDS = 300

CONTENT_TYPE_EXTENSIONS = {
    "image/jpeg": "jpg",
    "image/png": "png",
    "image/webp": "webp",
    "image/heic": "heic",
}

s3 = boto3.client("s3", config=Config(signature_version="s3v4"))
table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def _user_id(event):
    try:
        return event["requestContext"]["authorizer"]["jwt"]["claims"]["sub"]
    except (KeyError, TypeError):
        return None


def handler(event, context):
    user_id = _user_id(event)
    if not user_id:
        return _response(401, {"message": "unauthorized"})

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "request body must be valid JSON"})

    content_type = str(body.get("contentType", "")).lower()
    extension = CONTENT_TYPE_EXTENSIONS.get(content_type)
    if not extension:
        return _response(400, {"message": "unsupported contentType"})

    photo_id = str(uuid.uuid4())
    key = "photos/{}/{}.{}".format(user_id, photo_id, extension)

    upload_url = s3.generate_presigned_url(
        ClientMethod="put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": content_type},
        ExpiresIn=URL_EXPIRY_SECONDS,
    )

    table.put_item(
        Item={
            "PK": "PHOTO#{}".format(photo_id),
            "SK": "META",
            "feed": "PHOTO",
            "createdAt": int(time.time()),
            "photoId": photo_id,
            "ownerId": user_id,
            "contentType": content_type,
            "s3Key": key,
            "likes": 0,
        }
    )

    return _response(
        200,
        {
            "photoId": photo_id,
            "key": key,
            "uploadUrl": upload_url,
            "expiresIn": URL_EXPIRY_SECONDS,
        },
    )
