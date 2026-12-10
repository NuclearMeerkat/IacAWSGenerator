import json
import os

import boto3

BUCKET = os.environ["RECEIPTS_BUCKET"]
TABLE_NAME = os.environ["ORDERS_TABLE"]

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

orders_table = dynamodb.Table(TABLE_NAME)


def lambda_handler(event, context):
    records = event.get("Records", [])
    processed = 0

    for record in records:
        order = json.loads(record["body"])
        order_id = order["orderId"]
        payload = json.dumps(order)

        orders_table.put_item(
            Item={
                "orderId": order_id,
                "payload": payload,
            }
        )

        receipt = {
            "orderId": order_id,
            "order": order,
        }
        s3.put_object(
            Bucket=BUCKET,
            Key="receipts/{}.json".format(order_id),
            Body=json.dumps(receipt),
            ContentType="application/json",
        )

        processed += 1

    return {"processed": processed}
