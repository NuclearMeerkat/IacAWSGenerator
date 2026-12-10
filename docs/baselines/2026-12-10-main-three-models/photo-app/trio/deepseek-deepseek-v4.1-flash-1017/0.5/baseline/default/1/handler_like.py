"""Toggle a like on a photo for the calling Cognito user."""

import json
import os
from datetime import datetime, timezone

import boto3

TABLE = boto3.resource("dynamodb").Table(os.environ["PHOTO_TABLE"])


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

    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if not photo_id:
        return _response(400, {"message": "photoId is required"})

    meta_key = {"pk": f"PHOTO#{photo_id}", "sk": "META"}
    photo = TABLE.get_item(Key=meta_key).get("Item")
    if not photo:
        return _response(404, {"message": "Photo not found"})

    like_key = {"pk": f"PHOTO#{photo_id}", "sk": f"LIKE#{user_id}"}
    existing_like = TABLE.get_item(Key=like_key).get("Item")

    if existing_like:
        TABLE.delete_item(Key=like_key)
        updated = TABLE.update_item(
            Key=meta_key,
            UpdateExpression="SET likeCount = if_not_exists(likeCount, :zero) - :one",
            ExpressionAttributeValues={":one": 1, ":zero": 0},
            ReturnValues="UPDATED_NEW",
        )
        liked = False
    else:
        TABLE.put_item(
            Item={
                "pk": like_key["pk"],
                "sk": like_key["sk"],
                "photoId": photo_id,
                "userId": user_id,
                "createdAt": datetime.now(timezone.utc).isoformat(),
            }
        )
        updated = TABLE.update_item(
            Key=meta_key,
            UpdateExpression="SET likeCount = if_not_exists(likeCount, :zero) + :one",
            ExpressionAttributeValues={":one": 1, ":zero": 0},
            ReturnValues="UPDATED_NEW",
        )
        liked = True

    like_count = int(updated.get("Attributes", {}).get("likeCount", 0))

    return _response(
        200,
        {
            "photoId": photo_id,
            "liked": liked,
            "likeCount": like_count,
        },
    )
