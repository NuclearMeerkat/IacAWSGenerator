import json
import os
import uuid
from datetime import datetime, timezone

import boto3

_table = boto3.resource("dynamodb").Table(os.environ["NOTES_TABLE"])


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"content-type": "application/json"},
        "body": json.dumps(body),
    }


def lambda_handler(event, context):
    route_key = event.get("routeKey", "")

    if route_key == "GET /health":
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes":
        try:
            payload = json.loads(event.get("body") or "{}")
        except json.JSONDecodeError:
            return _response(400, {"error": "invalid JSON body"})

        if not isinstance(payload, dict):
            return _response(400, {"error": "body must be a JSON object"})

        note_id = str(uuid.uuid4())
        item = {
            "noteId": note_id,
            "createdAt": datetime.now(timezone.utc).isoformat(),
            "note": payload.get("note", ""),
        }
        if "title" in payload:
            item["title"] = payload["title"]

        _table.put_item(Item=item)
        return _response(201, {"noteId": note_id})

    return _response(404, {"error": "not found"})
