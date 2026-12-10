import json
import os

import boto3
from botocore.exceptions import ClientError

TABLE_NAME = os.environ["ORDERS_TABLE"]

dynamodb = boto3.resource("dynamodb")
table = dynamodb.Table(TABLE_NAME)


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    path_params = event.get("pathParameters") or {}
    order_id = path_params.get("id")

    if not order_id:
        return _response(400, {"error": "missing order id"})

    try:
        result = table.get_item(Key={"orderId": order_id})
    except ClientError as exc:
        return _response(500, {"error": str(exc)})

    item = result.get("Item")
    if not item:
        return _response(404, {"error": "order not found"})

    return _response(200, item)
