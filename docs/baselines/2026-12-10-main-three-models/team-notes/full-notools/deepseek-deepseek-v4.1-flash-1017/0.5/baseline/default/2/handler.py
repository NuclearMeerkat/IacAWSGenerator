import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ.get("NOTES_TABLE", "notes")
_dynamodb = boto3.resource("dynamodb")
_table = _dynamodb.Table(TABLE_NAME)


def lambda_handler(event, context):
    """Single handler for the HTTP API (payload format v2).

    GET  /health -> health check
    POST /notes  -> create a note with a generated UUID noteId
    """
    route_key = event.get("routeKey", "")
    method = event.get("requestContext", {}).get("http", {}).get("method", "")

    if route_key == "GET /health" or (not route_key and method == "GET"):
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes" or (not route_key and method == "POST"):
        return _create_note(event)

    return _response(404, {"error": "not found"})


def _create_note(event):
    raw_body = event.get("body") or "{}"
    try:
        payload = json.loads(raw_body)
    except (json.JSONDecodeError, TypeError):
        return _response(400, {"error": "invalid JSON body"})

    if not isinstance(payload, dict):
        return _response(400, {"error": "body must be a JSON object"})

    note_id = str(uuid.uuid4())
    item = {
        "noteId": note_id,
        "content": payload.get("content", ""),
        "createdAt": datetime.now(timezone.utc).isoformat(),
    }

    _table.put_item(Item=item)

    return _response(201, {"noteId": note_id})


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }
