import json
import os

import boto3

s3 = boto3.client("s3")
dynamodb = boto3.resource("dynamodb")

BUCKET = os.environ["PHOTOS_BUCKET"]
PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]


def handler(event, context):
    items = dynamodb.Table(PHOTOS_TABLE).scan(Limit=50).get("Items", [])

    photos = []
    for item in items:
        view_url = s3.generate_presigned_url(
            "get_object",
            Params={"Bucket": BUCKET, "Key": item["s3_key"]},
            ExpiresIn=900,
        )
        photos.append(
            {
                "photo_id": item["photo_id"],
                "user_id": item["user_id"],
                "likes": int(item.get("likes_count", 0)),
                "created_at": item.get("created_at"),
                "url": view_url,
            }
        )

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photos": photos}),
    }
