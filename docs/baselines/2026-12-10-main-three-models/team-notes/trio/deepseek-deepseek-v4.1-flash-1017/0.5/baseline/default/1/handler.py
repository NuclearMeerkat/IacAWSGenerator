import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]
_table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    route = event.get("rawPath", "")
    method = event.get("requestContext", {}).get("http", {}).get("method", "")

    if route == "/health" and method == "GET":
        return _response(200, {"status": "ok"})

    if route == "/notes" and method == "POST":
        raw_body = event.get("body") or "{}"
        if event.get("isBase64Encoded"):
            import base64

            raw_body = base64.b64decode(raw_body).decode("utf-8")

        try:
            payload = json.loads(raw_body)
        except json.JSONDecodeError:
            return _response(400, {"error": "invalid JSON body"})

        text = payload.get("text")
        if not text:
            return _response(400, {"error": "missing required field: text"})

        note_id = str(uuid.uuid4())
        item = {
            "noteId": note_id,
            "text": text,
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
        _table.put_item(Item=item)

        return _response(201, item)

    return _response(404, {"error": "not found"})
