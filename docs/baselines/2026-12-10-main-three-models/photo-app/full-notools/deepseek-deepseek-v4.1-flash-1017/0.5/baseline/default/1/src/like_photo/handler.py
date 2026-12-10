import datetime
import json
import os

import boto3
from botocore.exceptions import ClientError

table = boto3.resource("dynamodb").Table(os.environ["TABLE_NAME"])


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if not photo_id:
        return _response(400, {"error": "photoId is required"})

    claims = event["requestContext"]["authorizer"]["jwt"]["claims"]
    user_id = claims["sub"]

    photo_key = {"pk": f"PHOTO#{photo_id}", "sk": "META"}
    photo = table.get_item(Key=photo_key, ConsistentRead=True).get("Item")
    if photo is None:
        return _response(404, {"error": "photo not found"})

    like_item = {
        "pk": f"PHOTO#{photo_id}",
        "sk": f"LIKE#{user_id}",
        "photoId": photo_id,
        "userId": user_id,
        "createdAt": datetime.datetime.now(datetime.timezone.utc).isoformat(),
    }

    try:
        table.put_item(
            Item=like_item,
            ConditionExpression="attribute_not_exists(pk)",
        )
    except ClientError as exc:
        if exc.response["Error"]["Code"] == "ConditionalCheckFailedException":
            return _response(
                200,
                {
                    "photoId": photo_id,
                    "liked": True,
                    "alreadyLiked": True,
                    "likeCount": int(photo.get("likeCount", 0)),
                },
            )
        raise

    updated = table.update_item(
        Key=photo_key,
        UpdateExpression="ADD likeCount :one",
        ExpressionAttributeValues={":one": 1},
        ReturnValues="UPDATED_NEW",
    )

    return _response(
        200,
        {
            "photoId": photo_id,
            "liked": True,
            "alreadyLiked": False,
            "likeCount": int(updated["Attributes"]["likeCount"]),
        },
    )
