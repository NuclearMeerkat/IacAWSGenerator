import json
import os
from datetime import datetime, timezone

import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

ORDERS_TABLE_NAME = os.environ["ORDERS_TABLE_NAME"]
RECEIPTS_BUCKET_NAME = os.environ["RECEIPTS_BUCKET_NAME"]

table = dynamodb.Table(ORDERS_TABLE_NAME)


def lambda_handler(event, context):
    """Consume orders from SQS, persist them and write a JSON receipt to S3."""
    records = event.get("Records", [])

    for record in records:
        order = json.loads(record["body"])
        order_id = order["orderId"]

        table.put_item(Item=order)

        receipt = {
            "orderId": order_id,
            "receivedAt": datetime.now(timezone.utc).isoformat(),
            "messageId": record.get("messageId"),
            "order": order,
        }

        s3.put_object(
            Bucket=RECEIPTS_BUCKET_NAME,
            Key=f"receipts/{order_id}.json",
            Body=json.dumps(receipt).encode("utf-8"),
            ContentType="application/json",
        )

    return {"processed": len(records)}
