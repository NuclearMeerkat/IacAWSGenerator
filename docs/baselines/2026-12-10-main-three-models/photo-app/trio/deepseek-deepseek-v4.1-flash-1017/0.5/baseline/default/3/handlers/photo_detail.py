import json
import os

import boto3

photos = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])
CLOUDFRONT_DOMAIN = os.environ["CLOUDFRONT_DOMAIN"]


def response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body, default=str),
    }


def handler(event, context):
    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if not photo_id:
        return response(400, {"message": "photoId is required"})

    result = photos.get_item(Key={"photoId": photo_id})
    item = result.get("Item")
    if not item:
        return response(404, {"message": "photo not found"})

    return response(
        200,
        {
            "photoId": item["photoId"],
            "userId": item["userId"],
            "imageUrl": f"https://{CLOUDFRONT_DOMAIN}/{item['s3Key']}",
            "likeCount": int(item.get("likeCount", 0)),
            "createdAt": item.get("createdAt", ""),
        },
    )
