import json
import os

import boto3

dynamodb = boto3.resource("dynamodb")

table = dynamodb.Table(os.environ["ORDERS_TABLE"])


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    order_id = (event.get("pathParameters") or {}).get("id")

    if not order_id:
        return _response(400, {"error": "missing order id"})

    result = table.get_item(Key={"orderId": order_id})
    item = result.get("Item")

    if not item:
        return _response(404, {"error": "order not found"})

    return _response(
        200,
        {
            "orderId": item["orderId"],
            "status": item.get("status"),
            "processedAt": item.get("processedAt"),
            "order": json.loads(item["order"]) if item.get("order") else None,
        },
    )
