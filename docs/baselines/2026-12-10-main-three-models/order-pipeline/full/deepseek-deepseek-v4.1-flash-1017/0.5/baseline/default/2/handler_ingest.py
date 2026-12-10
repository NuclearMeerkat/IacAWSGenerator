import base64
import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")

ORDERS_QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def lambda_handler(event, context):
    """Accept a new order from POST /orders and enqueue it for processing."""
    raw_body = event.get("body")
    if event.get("isBase64Encoded") and raw_body:
        raw_body = base64.b64decode(raw_body).decode("utf-8")

    try:
        order = json.loads(raw_body) if raw_body else {}
    except (TypeError, ValueError):
        return _response(400, {"message": "Request body must be valid JSON"})

    if not isinstance(order, dict):
        return _response(400, {"message": "Request body must be a JSON object"})

    order_id = order.get("orderId") or str(uuid.uuid4())
    order["orderId"] = order_id

    sqs.send_message(QueueUrl=ORDERS_QUEUE_URL, MessageBody=json.dumps(order))

    return _response(202, {"orderId": order_id, "status": "accepted"})


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }
