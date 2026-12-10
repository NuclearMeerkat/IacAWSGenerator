import json
import os

import boto3
from botocore.exceptions import ClientError

dynamodb = boto3.resource("dynamodb")

PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]
LIKES_TABLE = os.environ["LIKES_TABLE"]

likes = dynamodb.Table(LIKES_TABLE)
photos = dynamodb.Table(PHOTOS_TABLE)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    photo_id = (event.get("pathParameters") or {}).get("photo_id")
    method = event.get("httpMethod", "POST")

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"error": "invalid JSON body"})

    user_id = body.get("user_id")
    if not photo_id or not user_id:
        return _response(400, {"error": "photo_id and user_id are required"})

    if method == "DELETE":
        try:
            likes.delete_item(
                Key={"photo_id": photo_id, "user_id": user_id},
                ConditionExpression="attribute_exists(photo_id)",
            )
        except ClientError as exc:
            if exc.response["Error"]["Code"] == "ConditionalCheckFailedException":
                return _response(404, {"error": "like not found"})
            raise

        photos.update_item(
            Key={"photo_id": photo_id},
            UpdateExpression="ADD likes :delta",
            ExpressionAttributeValues={":delta": -1},
        )
        return _response(200, {"photo_id": photo_id, "liked": False})

    try:
        likes.put_item(
            Item={"photo_id": photo_id, "user_id": user_id},
            ConditionExpression="attribute_not_exists(photo_id)",
        )
    except ClientError as exc:
        if exc.response["Error"]["Code"] == "ConditionalCheckFailedException":
            return _response(200, {"photo_id": photo_id, "liked": True})
        raise

    photos.update_item(
        Key={"photo_id": photo_id},
        UpdateExpression="ADD likes :delta",
        ExpressionAttributeValues={":delta": 1},
    )
    return _response(200, {"photo_id": photo_id, "liked": True})
