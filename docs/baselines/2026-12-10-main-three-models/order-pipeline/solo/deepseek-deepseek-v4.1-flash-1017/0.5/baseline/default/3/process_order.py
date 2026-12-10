import json
import os
import boto3

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")
TABLE = dynamodb.Table(os.environ["ORDERS_TABLE"])
BUCKET = os.environ["RECEIPTS_BUCKET"]


def lambda_handler(event, context):
    for record in event.get("Records", []):
        order = json.loads(record["body"])
        order_id = order["orderId"]
        TABLE.put_item(Item=order)
        receipt = {
            "orderId": order_id,
            "status": "received",
            "order": order,
        }
        s3.put_object(
            Bucket=BUCKET,
            Key=f"receipts/{order_id}.json",
            Body=json.dumps(receipt),
            ContentType="application/json",
        )
    return {"statusCode": 200}
