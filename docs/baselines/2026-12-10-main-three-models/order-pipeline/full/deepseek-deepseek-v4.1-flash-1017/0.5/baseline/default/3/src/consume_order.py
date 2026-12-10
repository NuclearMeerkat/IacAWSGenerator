"""SQS consumer: persist each order to DynamoDB and write a JSON receipt to S3."""

import json
import os

import boto3

table = boto3.resource("dynamodb").Table(os.environ["ORDERS_TABLE_NAME"])
s3 = boto3.client("s3")
RECEIPTS_BUCKET = os.environ["RECEIPTS_BUCKET_NAME"]


def handler(event, context):
    processed = 0

    for record in event.get("Records", []):
        order = json.loads(record["body"])
        order_id = order.get("orderId")
        if not order_id:
            raise ValueError("order message is missing orderId")

        table.put_item(
            Item={
                "orderId": order_id,
                "status": "RECEIVED",
                "order": json.dumps(order),
            }
        )

        receipt = {
            "orderId": order_id,
            "messageId": record.get("messageId"),
            "sentTimestamp": record.get("attributes", {}).get("SentTimestamp"),
            "order": order,
        }

        s3.put_object(
            Bucket=RECEIPTS_BUCKET,
            Key="receipts/{}.json".format(order_id),
            Body=json.dumps(receipt).encode("utf-8"),
            ContentType="application/json",
            ServerSideEncryption="AES256",
        )

        processed += 1

    return {"processed": processed}
