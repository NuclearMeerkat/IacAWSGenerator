import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")

ORDERS_QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def handler(event, context):
    body = json.loads(event.get("body") or "{}")
    order_id = str(uuid.uuid4())
    order = dict(body)
    order["orderId"] = order_id

    sqs.send_message(
        QueueUrl=ORDERS_QUEUE_URL,
        MessageBody=json.dumps(order),
    )

    return {
        "statusCode": 202,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"orderId": order_id}),
    }
