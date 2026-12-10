import json
import os
import uuid

import boto3

s3 = boto3.client("s3")
table = boto3.resource("dynamodb").Table(os.environ["PHOTO_TABLE"])
BUCKET = os.environ["PHOTO_BUCKET"]


def handler(event, context):
    user_id = event["requestContext"]["authorizer"]["jwt"]["claims"]["sub"]
    body = json.loads(event.get("body") or "{}")
    photo_id = str(uuid.uuid4())
    key = f"photos/{photo_id}"
    content_type = body.get("contentType", "image/jpeg")
    url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": key, "ContentType": content_type},
        ExpiresIn=3600,
    )
    table.put_item(
        Item={
            "photoId": photo_id,
            "ownerId": user_id,
            "key": key,
            "caption": body.get("caption", ""),
        }
    )
    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photoId": photo_id, "uploadUrl": url}),
    }
