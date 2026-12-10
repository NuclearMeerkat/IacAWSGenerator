import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")

QUEUE_URL = os.environ["ORDERS_QUEUE_URL"]


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    raw_body = event.get("body") or "{}"

    try:
        body = json.loads(raw_body)
    except json.JSONDecodeError:
        return _response(400, {"error": "request body must be valid JSON"})

    if not isinstance(body, dict):
        return _response(400, {"error": "request body must be a JSON object"})

    order_id = body.get("orderId") or str(uuid.uuid4())
    order = {
        "orderId": order_id,
        "customer": body.get("customer"),
        "items": body.get("items", []),
    }

    sqs.send_message(
        QueueUrl=QUEUE_URL,
        MessageBody=json.dumps(order),
        MessageAttributes={
            "orderId": {"DataType": "String", "StringValue": order_id}
        },
    )

    return _response(202, {"orderId": order_id, "status": "queued"})
