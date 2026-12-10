import base64
import json
import os
import uuid
from datetime import datetime, timezone

import boto3

_table = boto3.resource("dynamodb").Table(os.environ["NOTES_TABLE"])


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    route = event.get("routeKey", "")

    if route == "GET /health":
        return _response(200, {"status": "ok"})

    if route == "POST /notes":
        body = event.get("body") or "{}"
        if event.get("isBase64Encoded"):
            body = base64.b64decode(body).decode("utf-8")
        try:
            data = json.loads(body)
        except (TypeError, ValueError):
            return _response(400, {"error": "request body must be valid JSON"})
        if not isinstance(data, dict):
            return _response(400, {"error": "request body must be a JSON object"})

        item = {
            "noteId": str(uuid.uuid4()),
            "text": data.get("text", ""),
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
        _table.put_item(Item=item)
        return _response(201, item)

    return _response(404, {"error": "not found"})
