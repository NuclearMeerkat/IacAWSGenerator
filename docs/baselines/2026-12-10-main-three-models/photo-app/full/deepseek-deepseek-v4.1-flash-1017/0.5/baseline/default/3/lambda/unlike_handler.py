"""DELETE /photos/{photoId}/like - removes a like for the calling user."""

import json
import os

import boto3
from botocore.exceptions import ClientError

dynamodb = boto3.client("dynamodb")

PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]
LIKES_TABLE = os.environ["LIKES_TABLE"]


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]
    photo_id = (event.get("pathParameters") or {}).get("photoId")

    if not photo_id:
        return _response(400, {"message": "photoId is required"})

    try:
        dynamodb.transact_write_items(
            TransactItems=[
                {
                    "Delete": {
                        "TableName": LIKES_TABLE,
                        "Key": {
                            "photo_id": {"S": photo_id},
                            "user_id": {"S": user_id},
                        },
                        "ConditionExpression": "attribute_exists(photo_id)",
                    }
                },
                {
                    "Update": {
                        "TableName": PHOTOS_TABLE,
                        "Key": {"photo_id": {"S": photo_id}},
                        "UpdateExpression": "SET like_count = if_not_exists(like_count, :zero) - :one",
                        "ConditionExpression": "attribute_exists(photo_id)",
                        "ExpressionAttributeValues": {
                            ":zero": {"N": "0"},
                            ":one": {"N": "1"},
                        },
                    }
                },
            ]
        )
    except ClientError as exc:
        code = exc.response["Error"]["Code"]
        if code in ("TransactionCanceledException", "ConditionalCheckFailedException"):
            return _response(409, {"message": "Photo not found or not liked"})
        raise

    return _response(200, {"photoId": photo_id, "liked": False})
