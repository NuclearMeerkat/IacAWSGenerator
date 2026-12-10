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
    params = event.get("queryStringParameters") or {}
    limit = min(int(params.get("limit", 20)), 50)

    kwargs = {"Limit": limit}
    if params.get("nextKey"):
        kwargs["ExclusiveStartKey"] = json.loads(params["nextKey"])

    result = photos.scan(**kwargs)

    items = [
        {
            "photoId": item["photoId"],
            "userId": item["userId"],
            "imageUrl": f"https://{CLOUDFRONT_DOMAIN}/{item['s3Key']}",
            "likeCount": int(item.get("likeCount", 0)),
            "createdAt": item.get("createdAt", ""),
        }
        for item in result.get("Items", [])
    ]

    body = {"photos": items}
    if "LastEvaluatedKey" in result:
        body["nextKey"] = json.dumps(result["LastEvaluatedKey"], default=str)

    return response(200, body)
