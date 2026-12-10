import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ.get("TABLE_NAME", "notes")
_table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, payload):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(payload),
    }


def handler(event, context):
    """Single entry point for GET /health and POST /notes."""
    route_key = event.get("routeKey") or ""
    path = event.get("rawPath") or event.get("path") or ""
    method = (event.get("requestContext", {}).get("http", {}).get("method")
              or event.get("httpMethod") or "").upper()

    if route_key == "GET /health" or (method == "GET" and path.rstrip("/").endswith("/health")):
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes" or (method == "POST" and path.rstrip("/").endswith("/notes")):
        return _create_note(event)

    return _response(404, {"error": "not found"})


def _create_note(event):
    try:
        body = json.loads(event.get("body") or "{}")
    except json.JSONDecodeError:
        return _response(400, {"error": "body must be valid JSON"})

    if not isinstance(body, dict):
        return _response(400, {"error": "body must be a JSON object"})

    note_id = str(body.get("noteId") or uuid.uuid4())
    item = {
        "noteId": note_id,
        "content": body.get("content", ""),
        "createdAt": datetime.now(timezone.utc).isoformat(),
    }
    if body.get("author"):
        item["author"] = body["author"]

    _table.put_item(Item=item)
    return _response(201, item)
