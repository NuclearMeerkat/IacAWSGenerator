"""List photos with like counts and whether the caller has liked each one."""

import json
import os
from urllib.parse import quote

import boto3
from boto3.dynamodb.conditions import Attr

TABLE_NAME = os.environ["PHOTO_TABLE"]
CDN_DOMAIN = os.environ.get("CDN_DOMAIN", "").strip()

DEFAULT_LIMIT = 20
MAX_LIMIT = 50
MAX_SCAN_ITEMS = 500

TABLE = boto3.resource("dynamodb").Table(TABLE_NAME)
DYNAMODB_CLIENT = boto3.client("dynamodb")


def _claims(event):
    try:
        return event["requestContext"]["authorizer"]["jwt"]["claims"]
    except (KeyError, TypeError):
        return None


def _response(status, body):
    return {
        "statusCode": status,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps(body),
    }


def _scan_photo_metadata():
    items = []
    scan_kwargs = {"FilterExpression": Attr("sk").eq("META")}

    while True:
        page = TABLE.scan(**scan_kwargs)
        items.extend(page.get("Items", []))

        last_key = page.get("LastEvaluatedKey")
        if not last_key or len(items) >= MAX_SCAN_ITEMS:
            break
        scan_kwargs["ExclusiveStartKey"] = last_key

    return items


def _liked_photo_ids(user_id, photo_ids):
    if not photo_ids:
        return set()

    keys = [
        {"pk": {"S": f"PHOTO#{photo_id}"}, "sk": {"S": f"LIKE#{user_id}"}}
        for photo_id in photo_ids
    ]

    liked = set()
    for start in range(0, len(keys), 100):
        response = DYNAMODB_CLIENT.batch_get_item(
            RequestItems={TABLE_NAME: {"Keys": keys[start:start + 100]}}
        )
        for item in response.get("Responses", {}).get(TABLE_NAME, []):
            liked.add(item["pk"]["S"].split("#", 1)[1])

    return liked


def handler(event, context):
    claims = _claims(event)
    if not claims or not claims.get("sub"):
        return _response(401, {"message": "Unauthorized"})

    user_id = claims["sub"]

    params = event.get("queryStringParameters") or {}
    try:
        limit = int(params.get("limit", DEFAULT_LIMIT))
    except (TypeError, ValueError):
        limit = DEFAULT_LIMIT
    limit = max(1, min(limit, MAX_LIMIT))

    photos = _scan_photo_metadata()
    photos.sort(key=lambda item: item.get("createdAt", ""), reverse=True)
    photos = photos[:limit]

    photo_ids = [p["photoId"] for p in photos if p.get("photoId")]
    liked = _liked_photo_ids(user_id, photo_ids)

    results = []
    for photo in photos:
        photo_id = photo.get("photoId")
        if not photo_id:
            continue
        s3_key = photo.get("s3Key", "")
        results.append(
            {
                "photoId": photo_id,
                "ownerId": photo.get("ownerId"),
                "createdAt": photo.get("createdAt"),
                "likeCount": int(photo.get("likeCount", 0)),
                "likedByMe": photo_id in liked,
                "imageUrl": (
                    f"https://{CDN_DOMAIN}/{quote(s3_key)}"
                    if CDN_DOMAIN and s3_key
                    else None
                ),
            }
        )

    return _response(200, {"photos": results, "count": len(results)})
