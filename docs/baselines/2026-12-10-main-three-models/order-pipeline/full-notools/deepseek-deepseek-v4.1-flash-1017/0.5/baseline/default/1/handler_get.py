import json
import os

import boto3

TABLE_NAME = os.environ["ORDERS_TABLE"]

dynamodb = boto3.resource("dynamodb")
orders_table = dynamodb.Table(TABLE_NAME)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload, default=str),
    }


def lambda_handler(event, context):
    path_params = event.get("pathParameters") or {}
    order_id = path_params.get("id")

    if not order_id:
        return _response(400, {"error": "missing order id"})

    result = orders_table.get_item(Key={"orderId": order_id})
    item = result.get("Item")

    if not item:
        return _response(404, {"error": "order not found"})

    return _response(200, item)
