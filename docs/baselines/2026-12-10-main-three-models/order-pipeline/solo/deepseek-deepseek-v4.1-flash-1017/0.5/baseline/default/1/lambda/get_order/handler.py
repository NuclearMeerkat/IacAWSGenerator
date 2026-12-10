import json
import os

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]

dynamodb = boto3.resource("dynamodb")
table = dynamodb.Table(TABLE_NAME)


def handler(event, context):
    order_id = (event.get("pathParameters") or {}).get("id")
    if not order_id:
        return _response(400, {"message": "missing order id"})

    result = table.get_item(Key={"orderId": order_id})
    item = result.get("Item")
    if not item:
        return _response(404, {"message": "order not found"})

    return _response(200, {"orderId": item["orderId"], "order": item.get("order")})


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }
