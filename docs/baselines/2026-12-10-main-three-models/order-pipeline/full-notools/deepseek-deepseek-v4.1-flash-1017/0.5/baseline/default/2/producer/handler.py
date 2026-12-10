import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")
QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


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
        return _response(400, {"error": "invalid JSON body"})

    if not isinstance(body, dict):
        return _response(400, {"error": "body must be a JSON object"})

    order_id = body.get("orderId") or str(uuid.uuid4())
    order = dict(body)
    order["orderId"] = order_id

    sqs.send_message(QueueUrl=QUEUE_URL, MessageBody=json.dumps(order))

    return _response(202, {"orderId": order_id, "status": "accepted"})
