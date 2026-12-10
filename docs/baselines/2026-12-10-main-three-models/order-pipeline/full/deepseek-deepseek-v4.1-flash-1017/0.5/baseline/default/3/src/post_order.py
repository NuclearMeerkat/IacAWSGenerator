"""POST /orders handler: enqueue the incoming order on the orders SQS queue."""

import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")
ORDERS_QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "request body must be valid JSON"})

    if not isinstance(body, dict):
        return _response(400, {"message": "request body must be a JSON object"})

    order_id = str(uuid.uuid4())
    order = dict(body)
    order["orderId"] = order_id

    sqs.send_message(QueueUrl=ORDERS_QUEUE_URL, MessageBody=json.dumps(order))

    return _response(202, {"orderId": order_id, "status": "accepted"})
