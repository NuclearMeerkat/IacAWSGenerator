import json
import os
import uuid

import boto3

dynamodb = boto3.resource("dynamodb")
table = dynamodb.Table(os.environ["TABLE_NAME"])


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def handler(event, context):
    route_key = event.get("routeKey") or ""
    method = (event.get("requestContext", {}).get("http", {}) or {}).get("method", "")

    if route_key == "GET /health" or (not route_key and method == "GET"):
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes" or (not route_key and method == "POST"):
        try:
            payload = json.loads(event.get("body") or "{}")
        except json.JSONDecodeError:
            return _response(400, {"error": "body must be valid JSON"})

        text = payload.get("text")
        if not text:
            return _response(400, {"error": "text is required"})

        note = {
            "noteId": payload.get("noteId") or str(uuid.uuid4()),
            "text": text,
        }
        table.put_item(Item=note)
        return _response(201, note)

    return _response(404, {"error": "not found"})
