"""GET /orders/{id} handler: read a single order from the orders table."""

import json
import os

import boto3
from botocore.exceptions import ClientError

table = boto3.resource("dynamodb").Table(os.environ["ORDERS_TABLE_NAME"])


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload, default=str),
    }


def handler(event, context):
    path_parameters = event.get("pathParameters") or {}
    order_id = path_parameters.get("id")

    if not order_id:
        return _response(400, {"message": "missing order id"})

    try:
        result = table.get_item(Key={"orderId": order_id})
    except ClientError as exc:
        return _response(500, {"message": exc.response["Error"]["Message"]})

    item = result.get("Item")
    if item is None:
        return _response(404, {"message": "order not found"})

    return _response(200, item)
