"""GET /orders/{id} handler: read a single order from the orders table."""

import json
import os

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]

dynamodb = boto3.resource("dynamodb")

table = dynamodb.Table(TABLE_NAME)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload, default=str),
    }


def handler(event, context):
    path_params = event.get("pathParameters") or {}
    order_id = path_params.get("id")

    if not order_id:
        return _response(400, {"message": "Missing order id"})

    result = table.get_item(Key={"orderId": order_id})
    item = result.get("Item")

    if not item:
        return _response(404, {"message": "Order not found"})

    return _response(200, item)
