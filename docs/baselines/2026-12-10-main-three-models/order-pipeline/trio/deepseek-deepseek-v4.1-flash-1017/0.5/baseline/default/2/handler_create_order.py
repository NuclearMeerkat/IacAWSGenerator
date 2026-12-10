"""POST /orders handler: validate the order and enqueue it on the orders queue."""

import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")

QUEUE_URL = os.environ["QUEUE_URL"]


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "Invalid JSON body"})

    if not isinstance(body, dict) or not body.get("items"):
        return _response(400, {"message": "Order must include a non-empty items list"})

    order = {
        "orderId": str(uuid.uuid4()),
        "items": body["items"],
    }
    if "customerId" in body:
        order["customerId"] = body["customerId"]

    sqs.send_message(QueueUrl=QUEUE_URL, MessageBody=json.dumps(order))

    return _response(202, {"orderId": order["orderId"], "status": "accepted"})
