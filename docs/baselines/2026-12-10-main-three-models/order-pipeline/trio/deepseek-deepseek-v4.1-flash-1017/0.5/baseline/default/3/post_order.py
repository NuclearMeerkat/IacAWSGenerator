import json
import os
import uuid

import boto3

sqs = boto3.client("sqs")


def handler(event, context):
    body = event.get("body") or "{}"
    try:
        order = json.loads(body)
    except json.JSONDecodeError:
        return {"statusCode": 400, "body": json.dumps({"message": "invalid JSON"})}

    order.setdefault("orderId", str(uuid.uuid4()))
    sqs.send_message(QueueUrl=os.environ["QUEUE_URL"], MessageBody=json.dumps(order))
    return {
        "statusCode": 202,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"orderId": order["orderId"]}),
    }
