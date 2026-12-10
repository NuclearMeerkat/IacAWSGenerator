import json
import os
from datetime import datetime, timezone

import boto3
from botocore.exceptions import ClientError

dynamodb = boto3.resource("dynamodb")

LIKES_TABLE = os.environ["LIKES_TABLE"]
PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]
    photo_id = event["pathParameters"]["photoId"]

    body = json.loads(event.get("body") or "{}")
    liked = bool(body.get("liked", True))

    likes = dynamodb.Table(LIKES_TABLE)
    photos = dynamodb.Table(PHOTOS_TABLE)

    try:
        if liked:
            likes.put_item(
                Item={
                    "photo_id": photo_id,
                    "user_id": user_id,
                    "created_at": datetime.now(timezone.utc).isoformat(),
                }
            )
            photos.update_item(
                Key={"photo_id": photo_id},
                UpdateExpression="ADD likes_count :one",
                ExpressionAttributeValues={":one": 1},
            )
        else:
            likes.delete_item(Key={"photo_id": photo_id, "user_id": user_id})
            photos.update_item(
                Key={"photo_id": photo_id},
                UpdateExpression="ADD likes_count :neg",
                ExpressionAttributeValues={":neg": -1},
            )
    except ClientError as exc:
        return {
            "statusCode": 400,
            "headers": {"Content-Type": "application/json"},
            "body": json.dumps({"error": exc.response["Error"]["Code"]}),
        }

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photo_id": photo_id, "liked": liked}),
    }
