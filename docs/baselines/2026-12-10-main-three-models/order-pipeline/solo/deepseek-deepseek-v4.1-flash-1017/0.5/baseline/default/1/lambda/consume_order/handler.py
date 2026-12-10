import json
import os

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]
BUCKET_NAME = os.environ["BUCKET_NAME"]

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")
table = dynamodb.Table(TABLE_NAME)


def handler(event, context):
    for record in event["Records"]:
        message = json.loads(record["body"])
        order_id = message["orderId"]
        order = message.get("order", {})

        table.put_item(Item={"orderId": order_id, "order": order})

        receipt = {"orderId": order_id, "order": order}
        s3.put_object(
            Bucket=BUCKET_NAME,
            Key=f"receipts/{order_id}.json",
            Body=json.dumps(receipt),
            ContentType="application/json",
        )

    return {"batchItemFailures": []}
