import json
import os

import boto3

likes = boto3.resource("dynamodb").Table(os.environ["LIKE_TABLE"])


def handler(event, context):
    user_id = event["requestContext"]["authorizer"]["jwt"]["claims"]["sub"]
    photo_id = event["pathParameters"]["photoId"]
    if event["requestContext"]["http"]["method"] == "DELETE":
        likes.delete_item(Key={"photoId": photo_id, "userId": user_id})
        return {"statusCode": 200, "body": json.dumps({"liked": False})}
    likes.put_item(Item={"photoId": photo_id, "userId": user_id})
    return {"statusCode": 200, "body": json.dumps({"liked": True})}
