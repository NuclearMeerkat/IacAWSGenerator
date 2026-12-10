"""Issue a presigned S3 PUT URL scoped to the caller's Cognito identity."""

import json
import os
import uuid
from datetime import datetime, timezone

import boto3

s3 = boto3.client("s3")
dynamodb = boto3.resource("dynamodb")

BUCKET = os.environ["PHOTO_BUCKET"]
TABLE = dynamodb.Table(os.environ["PHOTO_TABLE"])
URL_EXPIRY = int(os.environ.get("UPLOAD_URL_EXPIRY", "300"))

ALLOWED_TYPES = {
    "image/jpeg": "jpg",
    "image/png": "png",
    "image/webp": "webp",
    "image/heic": "heic",
}


def _claims(event):
    try:
        return event["requestContext"]["authorizer"]["jwt"]["claims"]
    except (KeyError, TypeError):
        return None


def _response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    claims = _claims(event)
    if not claims or not claims.get("sub"):
        return _response(401, {"message": "Unauthorized"})

    user_id = claims["sub"]

    try:
        payload = json.loads(event.get("body") or "{}")
    except (TypeError, json.JSONDecodeError):
        return _response(400, {"message": "Invalid JSON body"})

    if not isinstance(payload, dict):
        return _response(400, {"message": "Invalid JSON body"})

    content_type = str(payload.get("contentType") or "").split(";")[0].strip().lower()
    if content_type not in ALLOWED_TYPES:
        return _response(
            400,
            {
                "message": "Unsupported contentType",
                "allowed": sorted(ALLOWED_TYPES),
            },
        )

    photo_id = uuid.uuid4().hex
    extension = ALLOWED_TYPES[content_type]
    s3_key = f"uploads/{user_id}/{photo_id}.{extension}"
    created_at = datetime.now(timezone.utc).isoformat()

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={
            "Bucket": BUCKET,
            "Key": s3_key,
            "ContentType": content_type,
        },
        ExpiresIn=URL_EXPIRY,
    )

    TABLE.put_item(
        Item={
            "pk": f"PHOTO#{photo_id}",
            "sk": "META",
            "photoId": photo_id,
            "ownerId": user_id,
            "s3Key": s3_key,
            "contentType": content_type,
            "createdAt": created_at,
            "likeCount": 0,
        }
    )

    return _response(
        200,
        {
            "photoId": photo_id,
            "s3Key": s3_key,
            "uploadUrl": upload_url,
            "expiresIn": URL_EXPIRY,
        },
    )
