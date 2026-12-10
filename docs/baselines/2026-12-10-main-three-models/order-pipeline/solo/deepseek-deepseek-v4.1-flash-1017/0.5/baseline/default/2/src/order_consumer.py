import json
import os

import boto3

s3 = boto3.client("s3")
dynamodb = boto3.resource("dynamodb")

ORDERS_TABLE = os.environ["ORDERS_TABLE"]
RECEIPTS_BUCKET = os.environ["RECEIPTS_BUCKET"]


def handler(event, context):
    table = dynamodb.Table(ORDERS_TABLE)

    for record in event.get("Records", []):
        order = json.loads(record["body"])
        order_id = order["orderId"]

        table.put_item(Item=order)

        s3.put_object(
            Bucket=RECEIPTS_BUCKET,
            Key=f"{order_id}.json",
            Body=json.dumps(order),
            ContentType="application/json",
        )

    return {"batchItemFailures": []}
