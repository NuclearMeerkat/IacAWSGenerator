import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")

ORDERS_QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def handler(event, context):
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return {
            "statusCode": 400,
            "headers": {"Content-Type": "application/json"},
            "body": json.dumps({"message": "invalid JSON body"}),
        }

    order_id = body.get("orderId") or str(uuid.uuid4())
    body["orderId"] = order_id

    sqs.send_message(QueueUrl=ORDERS_QUEUE_URL, MessageBody=json.dumps(body))

    return {
        "statusCode": 202,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"orderId": order_id}),
    }
