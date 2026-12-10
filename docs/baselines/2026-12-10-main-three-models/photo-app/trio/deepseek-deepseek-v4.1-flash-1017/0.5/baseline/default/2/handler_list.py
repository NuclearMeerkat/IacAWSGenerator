import json
import os

import boto3

table = boto3.resource("dynamodb").Table(os.environ["PHOTO_TABLE"])
CF = os.environ["CLOUDFRONT_DOMAIN"]


def handler(event, context):
    photo_id = (event.get("pathParameters") or {}).get("photoId")
    if photo_id:
        item = table.get_item(Key={"photoId": photo_id}).get("Item")
        if not item:
            return {"statusCode": 404, "body": json.dumps({"message": "not found"})}
        item["url"] = f"https://{CF}/{item['key']}"
        return {
            "statusCode": 200,
            "headers": {"Content-Type": "application/json"},
            "body": json.dumps(item),
        }
    items = table.scan().get("Items", [])
    for item in items:
        item["url"] = f"https://{CF}/{item['key']}"
    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photos": items}),
    }
