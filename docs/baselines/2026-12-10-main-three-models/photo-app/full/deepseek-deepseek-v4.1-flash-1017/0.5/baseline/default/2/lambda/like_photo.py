import json
import os
import time

import boto3
from botocore.exceptions import ClientError

REGION = os.environ.get("AWS_REGION", "us-east-1")
TABLE = os.environ["TABLE_NAME"]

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


def _adjust_count(table, meta_key, delta):
    try:
        result = table.update_item(
            Key=meta_key,
            UpdateExpression="ADD likeCount :delta",
            ExpressionAttributeValues={":delta": delta},
            ConditionExpression="attribute_exists(photoId)",
            ReturnValues="UPDATED_NEW",
        )
    except ClientError as error:
        if error.response["Error"]["Code"] == "ConditionalCheckFailedException":
            return None
        raise
    return int(result["Attributes"].get("likeCount", 0))


def _current_count(table, meta_key):
    result = table.get_item(Key=meta_key, ConsistentRead=True)
    item = result.get("Item") or {}
    return int(item.get("likeCount", 0))


def handler(event, context):
    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if not photo_id:
        return _response(400, {"message": "photoId is required"})

    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "invalid JSON body"})

    action = body.get("action", "like")
    if action not in ("like", "unlike"):
        return _response(400, {"message": "action must be 'like' or 'unlike'"})

    table = ddb.Table(TABLE)
    like_key = {"photoId": "LIKE#{}".format(photo_id), "sk": "USER#{}".format(user_id)}
    meta_key = {"photoId": photo_id, "sk": "META"}

    if action == "unlike":
        try:
            table.delete_item(
                Key=like_key,
                ConditionExpression="attribute_exists(photoId)",
            )
        except ClientError as error:
            if error.response["Error"]["Code"] != "ConditionalCheckFailedException":
                raise
            return _response(
                200,
                {
                    "photoId": photo_id,
                    "liked": False,
                    "likeCount": _current_count(table, meta_key),
                },
            )

        count = _adjust_count(table, meta_key, -1)
        if count is None:
            return _response(404, {"message": "photo not found"})
        return _response(200, {"photoId": photo_id, "liked": False, "likeCount": count})

    try:
        table.put_item(
            Item={
                "photoId": like_key["photoId"],
                "sk": like_key["sk"],
                "userId": user_id,
                "createdAt": int(time.time()),
            },
            ConditionExpression="attribute_not_exists(photoId)",
        )
    except ClientError as error:
        if error.response["Error"]["Code"] != "ConditionalCheckFailedException":
            raise
        return _response(
            200,
            {
                "photoId": photo_id,
                "liked": True,
                "likeCount": _current_count(table, meta_key),
            },
        )

    count = _adjust_count(table, meta_key, 1)
    if count is None:
        return _response(404, {"message": "photo not found"})
    return _response(200, {"photoId": photo_id, "liked": True, "likeCount": count})
