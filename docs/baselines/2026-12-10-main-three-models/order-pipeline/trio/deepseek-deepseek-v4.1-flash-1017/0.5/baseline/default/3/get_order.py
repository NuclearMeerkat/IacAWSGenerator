import json
import os

import boto3

dynamodb = boto3.resource("dynamodb")
table = dynamodb.Table(os.environ["TABLE_NAME"])


def handler(event, context):
    order_id = (event.get("pathParameters") or {}).get("id")
    if not order_id:
        return {"statusCode": 400, "body": json.dumps({"message": "missing id"})}

    item = table.get_item(Key={"orderId": order_id}).get("Item")
    if not item:
        return {"statusCode": 404, "body": json.dumps({"message": "not found"})}

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(item, default=str),
    }
