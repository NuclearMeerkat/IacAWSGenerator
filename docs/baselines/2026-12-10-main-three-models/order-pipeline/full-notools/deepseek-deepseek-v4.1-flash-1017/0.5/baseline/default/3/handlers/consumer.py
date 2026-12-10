import json
import os

import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

ORDERS_TABLE = os.environ["ORDERS_TABLE"]
RECEIPTS_BUCKET = os.environ["RECEIPTS_BUCKET"]

table = dynamodb.Table(ORDERS_TABLE)


def handler(event, context):
    for record in event.get("Records", []):
        order = json.loads(record["body"])
        order_id = order["orderId"]

        table.put_item(Item={"orderId": order_id, "order": order})

        s3.put_object(
            Bucket=RECEIPTS_BUCKET,
            Key="receipts/{}.json".format(order_id),
            Body=json.dumps(order),
            ContentType="application/json",
        )
