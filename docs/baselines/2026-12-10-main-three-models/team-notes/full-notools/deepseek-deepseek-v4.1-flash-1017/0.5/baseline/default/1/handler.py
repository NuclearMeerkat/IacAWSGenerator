import base64
import datetime
import json
import os
import uuid

import boto3

TABLE_NAME = os.environ["TABLE_NAME"]
table = boto3.resource("dynamodb").Table(TABLE_NAME)


def _response(status_code, body):
    return {
        "statusCode": status_code,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def lambda_handler(event, context):
    route_key = event.get("routeKey")
    if not route_key:
        route_key = event.get("requestContext", {}).get("http", {}).get("routeKey")

    if route_key == "GET /health":
        return _response(200, {"status": "ok"})

    if route_key == "POST /notes":
        raw_body = event.get("body") or "{}"
        if event.get("isBase64Encoded"):
            raw_body = base64.b64decode(raw_body).decode("utf-8")

        try:
            payload = json.loads(raw_body)
        except (TypeError, ValueError):
            return _response(400, {"error": "Invalid JSON body"})

        content = payload.get("content")
        if not isinstance(content, str) or not content.strip():
            return _response(400, {"error": "content is required"})

        note_id = str(uuid.uuid4())
        table.put_item(
            Item={
                "noteId": note_id,
                "content": content,
                "createdAt": datetime.datetime.now(datetime.timezone.utc).isoformat(),
            }
        )
        return _response(201, {"noteId": note_id})

    return _response(404, {"error": "Not found"})
