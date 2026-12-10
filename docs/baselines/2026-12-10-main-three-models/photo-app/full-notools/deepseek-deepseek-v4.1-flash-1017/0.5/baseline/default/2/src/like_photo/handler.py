"""Likes and unlikes a photo, keeping the counter and per-user records in sync."""

import json
import os
import time

import boto3
from botocore.exceptions import ClientError

TABLE_NAME = os.environ["TABLE_NAME"]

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

    photo_id = (event.get("pathParameters") or {}).get("id")
    if not photo_id:
        return _response(400, {"message": "photo id is required"})

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "request body must be valid JSON"})

    action = str(body.get("action", "like")).lower()
    if action not in ("like", "unlike"):
        return _response(400, {"message": "action must be 'like' or 'unlike'"})

    photo_key = {"PK": "PHOTO#{}".format(photo_id), "SK": "META"}
    like_key = {"PK": "PHOTO#{}".format(photo_id), "SK": "LIKE#{}".format(user_id)}

    photo = table.get_item(Key=photo_key, ConsistentRead=True).get("Item")
    if not photo:
        return _response(404, {"message": "photo not found"})

    likes = int(photo.get("likes", 0))

    if action == "like":
        try:
            table.put_item(
                Item={
                    "PK": like_key["PK"],
                    "SK": like_key["SK"],
                    "photoId": photo_id,
                    "userId": user_id,
                    "createdAt": int(time.time()),
                },
                ConditionExpression="attribute_not_exists(PK)",
            )
            result = table.update_item(
                Key=photo_key,
                UpdateExpression="ADD likes :one",
                ExpressionAttributeValues={":one": 1},
                ReturnValues="UPDATED_NEW",
            )
            likes = int(result["Attributes"]["likes"])
        except ClientError as exc:
            if exc.response["Error"]["Code"] != "ConditionalCheckFailedException":
                raise
        return _response(200, {"photoId": photo_id, "likes": likes, "liked": True})

    try:
        table.delete_item(Key=like_key, ConditionExpression="attribute_exists(PK)")
        result = table.update_item(
            Key=photo_key,
            UpdateExpression="ADD likes :minus_one",
            ConditionExpression="attribute_exists(likes) AND likes > :zero",
            ExpressionAttributeValues={":minus_one": -1, ":zero": 0},
            ReturnValues="UPDATED_NEW",
        )
        likes = int(result["Attributes"]["likes"])
    except ClientError as exc:
        if exc.response["Error"]["Code"] != "ConditionalCheckFailedException":
            raise

    return _response(200, {"photoId": photo_id, "likes": likes, "liked": False})
