import json
import os
import time
import uuid

import boto3
from botocore.config import Config

REGION = os.environ.get("AWS_REGION", "us-east-1")
BUCKET = os.environ["BUCKET_NAME"]
TABLE = os.environ["TABLE_NAME"]
CDN_DOMAIN = os.environ["CDN_DOMAIN"]
UPLOAD_EXPIRES_IN = 300

s3 = boto3.client("s3", region_name=REGION, config=Config(signature_version="s3v4"))
ddb = boto3.resource("dynamodb", region_name=REGION)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {
            "Content-Type": "application/json",
            "Access-Control-Allow-Origin": "*",
        },
        "body": json.dumps(payload),
    }


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "invalid JSON body"})

    content_type = body.get("contentType") or "image/jpeg"
    if not content_type.startswith("image/"):
        return _response(400, {"message": "only image uploads are supported"})

    photo_id = str(uuid.uuid4())
    s3_key = "photos/{}/{}".format(user_id, photo_id)

    upload_url = s3.generate_presigned_url(
        "put_object",
        Params={"Bucket": BUCKET, "Key": s3_key, "ContentType": content_type},
        ExpiresIn=UPLOAD_EXPIRES_IN,
    )

    ddb.Table(TABLE).put_item(
        Item={
            "photoId": photo_id,
            "sk": "META",
            "userId": user_id,
            "s3Key": s3_key,
            "contentType": content_type,
            "createdAt": int(time.time()),
            "likeCount": 0,
        }
    )

    return _response(
        200,
        {
            "photoId": photo_id,
            "uploadUrl": upload_url,
            "expiresIn": UPLOAD_EXPIRES_IN,
            "photoUrl": "https://{}/{}".format(CDN_DOMAIN, s3_key),
        },
    )
