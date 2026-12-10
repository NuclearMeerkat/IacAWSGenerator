import json
import os

import boto3

dynamodb = boto3.resource("dynamodb")
TABLE = dynamodb.Table(os.environ["ORDERS_TABLE_NAME"])


def lambda_handler(event, context):
    order_id = (event.get("pathParameters") or {}).get("id")
    if not order_id:
        return response(400, {"message": "Missing order id"})

    result = TABLE.get_item(Key={"orderId": order_id})
    item = result.get("Item")
    if not item:
        return response(404, {"message": "Order not found"})

    try:
        order = json.loads(item.get("payload", "{}"))
    except (TypeError, ValueError):
        order = item.get("payload")

    return response(
        200,
        {
            "orderId": item["orderId"],
            "order": order,
            "createdAt": item.get("createdAt"),
        },
    )


def response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }
