import json
import os
from datetime import datetime, timezone

import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

TABLE_NAME = os.environ["ORDERS_TABLE"]
BUCKET_NAME = os.environ["RECEIPTS_BUCKET"]

table = dynamodb.Table(TABLE_NAME)


def handler(event, context):
    failures = []

    for record in event.get("Records", []):
        try:
            order = json.loads(record["body"])
            order_id = order["orderId"]
            processed_at = datetime.now(timezone.utc).isoformat()

            table.put_item(
                Item={
                    "orderId": order_id,
                    "status": "processed",
                    "order": json.dumps(order),
                    "processedAt": processed_at,
                }
            )

            receipt = {
                "orderId": order_id,
                "processedAt": processed_at,
                "order": order,
            }

            s3.put_object(
                Bucket=BUCKET_NAME,
                Key="receipts/{}.json".format(order_id),
                Body=json.dumps(receipt),
                ContentType="application/json",
            )
        except Exception:
            failures.append({"itemIdentifier": record["messageId"]})

    return {"batchItemFailures": failures}
