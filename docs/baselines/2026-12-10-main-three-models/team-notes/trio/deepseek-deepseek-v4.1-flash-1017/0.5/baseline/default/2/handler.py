import json
import os
import uuid
from datetime import datetime, timezone

import boto3

TABLE_NAME = os.environ["NOTES_TABLE"]

dynamodb = boto3.resource("dynamodb")
table = dynamodb.Table(TABLE_NAME)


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
            return _response(400, {"error": "invalid JSON body"})

        content = payload.get("content")
        if not content:
            return _response(400, {"error": "content is required"})

        note = {
            "noteId": str(uuid.uuid4()),
            "content": content,
            "createdAt": datetime.now(timezone.utc).isoformat(),
        }
        table.put_item(Item=note)
        return _response(201, note)

    return _response(404, {"error": "not found"})
