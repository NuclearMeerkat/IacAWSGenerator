import json
import os

import boto3

TABLE_NAME = os.environ["ORDERS_TABLE"]
BUCKET_NAME = os.environ["RECEIPTS_BUCKET"]

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

table = dynamodb.Table(TABLE_NAME)


def handler(event, context):
    records = event.get("Records", [])

    for record in records:
        order = json.loads(record["body"])
        order_id = order["orderId"]

        table.put_item(
            Item={
                "orderId": order_id,
                "order": json.dumps(order),
            }
        )

        receipt = {
            "orderId": order_id,
            "status": "received",
            "messageId": record.get("messageId"),
            "order": order,
        }

        s3.put_object(
            Bucket=BUCKET_NAME,
            Key="receipts/{}.json".format(order_id),
            Body=json.dumps(receipt),
            ContentType="application/json",
        )

    return {"processed": len(records)}
