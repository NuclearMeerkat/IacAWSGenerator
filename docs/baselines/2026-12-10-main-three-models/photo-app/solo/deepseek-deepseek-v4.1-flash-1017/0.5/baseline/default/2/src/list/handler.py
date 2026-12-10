import json
import os

import boto3

table = boto3.resource("dynamodb").Table(os.environ["PHOTOS_TABLE"])


def handler(event, context):
    items = []
    kwargs = {}
    while True:
        page = table.scan(**kwargs)
        items.extend(page.get("Items", []))
        if "LastEvaluatedKey" not in page:
            break
        kwargs["ExclusiveStartKey"] = page["LastEvaluatedKey"]

    items.sort(key=lambda item: item.get("createdAt", 0), reverse=True)

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photos": items}, default=str),
    }
