import json
import os

import boto3
from botocore.exceptions import ClientError

likes = boto3.resource("dynamodb").Table(os.environ["LIKES_TABLE"])
photos = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    body = json.loads(event.get("body") or "{}")
    user_id = body.get("userId")
    photo_id = (event.get("pathParameters") or {}).get("photoId")

    if not user_id or not photo_id:
        return _response(400, {"error": "userId and photoId are required"})

    try:
        likes.put_item(
            Item={"photoId": photo_id, "userId": user_id},
            ConditionExpression="attribute_not_exists(photoId)",
        )
    except ClientError as exc:
        if exc.response["Error"]["Code"] == "ConditionalCheckFailedException":
            return _response(
                200,
                {"photoId": photo_id, "liked": True, "alreadyLiked": True},
            )
        raise

    photos.update_item(
        Key={"photoId": photo_id},
        UpdateExpression="ADD likeCount :one",
        ExpressionAttributeValues={":one": 1},
    )

    return _response(200, {"photoId": photo_id, "liked": True})
