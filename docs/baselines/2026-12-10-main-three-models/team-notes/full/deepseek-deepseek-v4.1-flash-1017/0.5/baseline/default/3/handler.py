import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ["NOTES_TABLE"]
_table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    route_key = event.get("routeKey", "")

    if route_key == "GET /health":
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes":
        try:
            payload = json.loads(event.get("body") or "{}")
        except json.JSONDecodeError:
            return _response(400, {"error": "body must be valid JSON"})

        text = payload.get("text")
        if not text:
            return _response(400, {"error": "text is required"})

        note_id = str(uuid.uuid4())
        item = {
            "noteId": note_id,
            "text": text,
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
        table.put_item(Item=item)
        return _response(201, item)

    return _response(404, {"error": "not found"})
