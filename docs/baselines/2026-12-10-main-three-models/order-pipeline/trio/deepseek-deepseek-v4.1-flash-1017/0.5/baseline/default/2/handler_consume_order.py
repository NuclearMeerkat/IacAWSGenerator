"""SQS consumer: persist each order to DynamoDB and write a JSON receipt to S3."""

import json
import os

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]
BUCKET_NAME = os.environ["BUCKET_NAME"]

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")

table = dynamodb.Table(TABLE_NAME)


def handler(event, context):
    records = event.get("Records", [])

    for record in records:
        order = json.loads(record["body"])
        order_id = order["orderId"]

        table.put_item(Item=order)

        s3.put_object(
            Bucket=BUCKET_NAME,
            Key="receipts/{}.json".format(order_id),
            Body=json.dumps(order),
            ContentType="application/json",
        )

    return {"processed": len(records)}
