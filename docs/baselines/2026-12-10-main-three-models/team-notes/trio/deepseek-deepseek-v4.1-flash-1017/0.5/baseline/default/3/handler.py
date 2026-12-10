import base64
import json
import os
import uuid
from decimal import Decimal

import boto3

TABLE = boto3.resource("dynamodb").Table(os.environ["TABLE_NAME"])


def lambda_handler(event, context):
    method = event.get("requestContext", {}).get("http", {}).get("method", "")
    path = event.get("rawPath", "")

    if method == "GET" and path == "/health":
        return _response(200, {"status": "ok"})

    if method == "POST" and path == "/notes":
        raw_body = event.get("body")
        if event.get("isBase64Encoded") and raw_body:
            raw_body = base64.b64decode(raw_body).decode("utf-8")

        try:
            data = json.loads(raw_body, parse_float=Decimal) if raw_body else {}
        except json.JSONDecodeError:
            data = {"content": raw_body}

        if not isinstance(data, dict):
            data = {"content": data}

        note_id = str(uuid.uuid4())
        item = dict(data)
        item["noteId"] = note_id
        TABLE.put_item(Item=item)
        return _response(201, {"noteId": note_id})

    return _response(404, {"message": "Not found"})


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }
