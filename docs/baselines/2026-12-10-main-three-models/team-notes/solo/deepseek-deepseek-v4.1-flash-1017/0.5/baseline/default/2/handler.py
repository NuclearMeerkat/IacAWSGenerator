import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]
_table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    route_key = event.get("routeKey", "")
    http = event.get("requestContext", {}).get("http", {})
    method = http.get("method", "")

    if route_key == "GET /health" or method == "GET":
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes" or method == "POST":
        try:
            payload = json.loads(event.get("body") or "{}")
        except json.JSONDecodeError:
            return _response(400, {"error": "invalid JSON body"})

        if not isinstance(payload, dict):
            return _response(400, {"error": "body must be a JSON object"})

        note_id = payload.get("noteId") or str(uuid.uuid4())
        item = {
            "noteId": note_id,
            "content": payload.get("content", ""),
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
        _table.put_item(Item=item)
        return _response(201, item)

    return _response(404, {"error": "not found"})
