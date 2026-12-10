import json
import os
from datetime import datetime, timezone

import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")
TABLE = dynamodb.Table(os.environ["ORDERS_TABLE_NAME"])
BUCKET = os.environ["RECEIPTS_BUCKET"]


def lambda_handler(event, context):
    for record in event.get("Records", []):
        message = json.loads(record["body"])
        order_id = message["orderId"]
        order = message.get("order", {})
        received_at = datetime.now(timezone.utc).isoformat()

        TABLE.put_item(
            Item={
                "orderId": order_id,
                "payload": json.dumps(order),
                "createdAt": received_at,
            }
        )

        receipt = {
            "orderId": order_id,
            "order": order,
            "receivedAt": received_at,
        }
        s3.put_object(
            Bucket=BUCKET,
            Key=f"receipts/{order_id}.json",
            Body=json.dumps(receipt),
            ContentType="application/json",
        )

    return {"statusCode": 200}
