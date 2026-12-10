import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")
QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def lambda_handler(event, context):
    try:
        body = event.get("body")
        if body is None:
            return response(400, {"message": "Missing request body"})
        order = json.loads(body) if isinstance(body, str) else body
        if not isinstance(order, dict):
            return response(400, {"message": "Order must be a JSON object"})
    except (TypeError, ValueError):
        return response(400, {"message": "Invalid JSON body"})

    order_id = str(uuid.uuid4())
    sqs.send_message(
        QueueUrl=QUEUE_URL,
        MessageBody=json.dumps({"orderId": order_id, "order": order}),
    )
    return response(202, {"orderId": order_id})


def response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }
