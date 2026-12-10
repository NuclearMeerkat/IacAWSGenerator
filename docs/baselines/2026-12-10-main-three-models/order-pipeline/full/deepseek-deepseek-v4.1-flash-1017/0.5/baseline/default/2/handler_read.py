import json
import os

import boto3
from botocore.exceptions import ClientError

dynamodb = boto3.resource("dynamodb")

ORDERS_TABLE_NAME = os.environ["ORDERS_TABLE_NAME"]

table = dynamodb.Table(ORDERS_TABLE_NAME)


def lambda_handler(event, context):
    """Serve GET /orders/{id} by reading a single order from DynamoDB."""
    path_parameters = event.get("pathParameters") or {}
    order_id = path_parameters.get("id")

    if not order_id:
        return _response(400, {"message": "Missing order id"})

    try:
        result = table.get_item(Key={"orderId": order_id})
    except ClientError as exc:
        return _response(
            500,
            {
                "message": "Could not read order",
                "error": exc.response.get("Error", {}).get("Code", "Unknown"),
            },
        )

    item = result.get("Item")
    if item is None:
        return _response(404, {"message": "Order not found"})

    return _response(200, item)


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload, default=str),
    }
