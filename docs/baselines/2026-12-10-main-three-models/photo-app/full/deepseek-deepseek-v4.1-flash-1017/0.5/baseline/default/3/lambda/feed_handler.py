"""GET /photos - lists recent photos with CloudFront signed URLs."""

import json
import os
from datetime import datetime, timedelta, timezone

import boto3
from botocore.signers import CloudFrontSigner

# cryptography ships with the Lambda Python runtime and is used for RSA signing.
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding

dynamodb = boto3.resource("dynamodb")
ssm = boto3.client("ssm")

PHOTOS_TABLE = os.environ["PHOTOS_TABLE"]
DISTRIBUTION_DOMAIN = os.environ["DISTRIBUTION_DOMAIN"]
KEY_PAIR_ID = os.environ["CLOUDFRONT_KEY_PAIR_ID"]
SIGNING_KEY_PARAM = os.environ["SIGNING_KEY_PARAM"]
URL_TTL_SECONDS = int(os.environ.get("SIGNED_URL_TTL_SECONDS", "900"))

_private_key = None


def _load_private_key():
    global _private_key
    if _private_key is None:
        pem = ssm.get_parameter(Name=SIGNING_KEY_PARAM, WithDecryption=True)["Parameter"]["Value"]
        _private_key = serialization.load_pem_private_key(pem.encode("utf-8"), password=None)
    return _private_key


def _rsa_signer(message):
    return _load_private_key().sign(message, padding.PKCS1v15(), hashes.SHA1())


def _signed_url(key):
    signer = CloudFrontSigner(KEY_PAIR_ID, _rsa_signer)
    expires = datetime.now(timezone.utc) + timedelta(seconds=URL_TTL_SECONDS)
    return signer.generate_presigned_url(
        f"https://{DISTRIBUTION_DOMAIN}/{key}", date_less_than=expires
    )


def handler(event, context):
    params = event.get("queryStringParameters") or {}
    limit = 20
    if params.get("limit"):
        try:
            limit = max(1, min(int(params["limit"]), 50))
        except ValueError:
            limit = 20

    response = dynamodb.Table(PHOTOS_TABLE).query(
        IndexName="by_created_at",
        KeyConditionExpression="gsi1pk = :pk",
        ExpressionAttributeValues={":pk": "PHOTO"},
        ScanIndexForward=False,
        Limit=limit,
    )

    photos = []
    for item in response.get("Items", []):
        photos.append(
            {
                "photoId": item["photo_id"],
                "owner": item["owner"],
                "createdAt": item["created_at"],
                "likeCount": int(item.get("like_count", 0)),
                "url": _signed_url(item["s3_key"]),
            }
        )

    return {
        "statusCode": 200,
        "headers": {"Content-Type": "application/json"},
        "body": json.dumps({"photos": photos}),
    }
