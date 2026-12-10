import json
import os
from datetime import datetime, timezone

import boto3

photos = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])
likes = boto3.resource("dynamodb").Table(os.environ["LIKES_TABLE"])


def response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body, default=str),
    }


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]
    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if not photo_id:
        return response(400, {"message": "photoId is required"})

    method = event["requestContext"]["http"]["method"]

    if method == "DELETE":
        likes.delete_item(Key={"photoId": photo_id, "userId": user_id})
        photos.update_item(
            Key={"photoId": photo_id},
            UpdateExpression="ADD likeCount :delta",
            ExpressionAttributeValues={":delta": -1},
        )
        return response(200, {"photoId": photo_id, "liked": False})

    likes.put_item(
        Item={
            "photoId": photo_id,
            "userId": user_id,
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
    )
    photos.update_item(
        Key={"photoId": photo_id},
        UpdateExpression="ADD likeCount :delta",
        ExpressionAttributeValues={":delta": 1},
    )
    return response(200, {"photoId": photo_id, "liked": True})
