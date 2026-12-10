import json
import os

import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")
table = dynamodb.Table(os.environ["TABLE_NAME"])


def handler(event, context):
    records = event.get("Records", [])
    for record in records:
        order = json.loads(record["body"])
        order_id = order["orderId"]
        table.put_item(Item=order)
        s3.put_object(
            Bucket=os.environ["BUCKET_NAME"],
            Key=f"receipts/{order_id}.json",
            Body=json.dumps(order),
            ContentType="application/json",
        )
    return {"processed": len(records)}
