import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")
QUEUE_URL = os.environ["QUEUE_URL"]


def handler(event, context):
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"message": "invalid JSON body"})

    order_id = str(uuid.uuid4())
    message = {"orderId": order_id, "order": body}

    sqs.send_message(QueueUrl=QUEUE_URL, MessageBody=json.dumps(message))

    return _response(201, {"orderId": order_id})


def _response(status, payload):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }
